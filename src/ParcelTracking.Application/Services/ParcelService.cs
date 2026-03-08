using Microsoft.AspNetCore.JsonPatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.DeliveryEstimation;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Application.Helpers;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Domain.Exceptions;
using ParcelTracking.Domain.Rules;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

using PagedResultParcels = ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelTracking.Application.DTOs.Parcels.ParcelDto>;

namespace ParcelTracking.Application.Services;

public partial class ParcelService : IParcelService
{
    private const int MaxTrackingNumberRetries = 3;

    private readonly IParcelTrackingDbContext _db;
    private readonly ILogger<ParcelService> _logger;
    private readonly IDeliveryEstimationService _estimationService;

    public ParcelService(
        IParcelTrackingDbContext db,
        ILogger<ParcelService> logger,
        IDeliveryEstimationService estimationService)
    {
        _db = db;
        _logger = logger;
        _estimationService = estimationService;
    }

    public async Task<ParcelDto> RegisterAsync(RegisterParcelRequest request)
    {
        await ValidateAddressesAsync(request);

        ValidateContentItems(request);

        var now = DateTimeOffset.UtcNow;

        var parcel = new Parcel
        {
            ShipperAddressId = request.ShipperAddressId,
            RecipientAddressId = request.RecipientAddressId,
            ServiceType = request.ServiceType,
            Status = ParcelStatus.LabelCreated,
            Description = request.Description,
            Weight = request.Weight.Value,
            WeightUnit = request.Weight.Unit,
            Length = request.Dimensions.Length,
            Width = request.Dimensions.Width,
            Height = request.Dimensions.Height,
            DimensionUnit = request.Dimensions.Unit,
            DeclaredValue = request.DeclaredValue.Amount,
            Currency = request.DeclaredValue.Currency,
            EstimatedDeliveryDate = null,
            IsTimeSensitive = true,
            DeliveryTimePromise = new TimeOnly(20, 0),
            CreatedAt = now,
            UpdatedAt = now,
            ContentItems = request.ContentItems.Select(ci => new ParcelContentItem
            {
                HsCode = ci.HsCode,
                Description = ci.Description,
                Quantity = ci.Quantity,
                UnitValue = ci.UnitValue,
                Currency = ci.Currency,
                Weight = ci.Weight,
                WeightUnit = ci.WeightUnit,
                CountryOfOrigin = ci.CountryOfOrigin
            }).ToList(),
            TrackingEvents = new List<TrackingEvent>
            {
                new TrackingEvent
                {
                    EventType = EventType.LabelCreated,
                    Description = "Label created, shipment information sent to carrier",
                    Timestamp = now,
                    LocationCity = null,
                    LocationState = null,
                    LocationCountry = null
                }
            }
        };

        for (var attempt = 0; attempt < MaxTrackingNumberRetries; attempt++)
        {
            parcel.TrackingNumber = TrackingNumberGenerator.Generate();

            try
            {
                _db.Parcels.Add(parcel);
                await _db.SaveChangesAsync();
                break;
            }
            catch (DbUpdateException ex)
                when (ex.InnerException?.Message.Contains("unique") == true)
            {
                if (attempt == MaxTrackingNumberRetries - 1)
                    throw;

                _db.Entry(parcel).State = EntityState.Detached;
            }
        }

        _logger.LogInformation(
            "Registered parcel {TrackingNumber} with ID {ParcelId}",
            parcel.TrackingNumber, parcel.Id);

        // Re-query with addresses in a single query
        var savedParcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .FirstOrDefaultAsync(p => p.Id == parcel.Id);

        // Calculate estimated delivery with timezone-aware time
        var estimate = _estimationService.Calculate(savedParcel!);

        // Use timezone-aware time if available, convert to UTC for PostgreSQL compatibility
        // PostgreSQL timestamp with time zone only accepts UTC offset (0)
        var estimatedDelivery = estimate.LatestDeliveryTime?.ToUniversalTime()
            ?? new DateTimeOffset(
                estimate.LatestDelivery.ToDateTime(TimeOnly.MinValue), 
                TimeSpan.Zero);

        savedParcel!.EstimatedDeliveryDate = estimatedDelivery;
        savedParcel.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();

        return MapToParcelDto(savedParcel);
    }

    public async Task<ParcelDto> GetByIdAsync(int id)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (parcel is null)
        {
            throw new ParcelNotFoundException(id);
        }

        return MapToParcelDto(parcel);
    }

    public async Task<ParcelTrackingDto> GetByTrackingNumberAsync(string trackingNumber)
    {
        var parcel = await _db.Parcels
            .Include(p => p.RecipientAddress)
            .Include(p => p.TrackingEvents)
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel is null)
        {
            throw new ParcelNotFoundException(trackingNumber);
        }

        return MapToTrackingDto(parcel);
    }

    public async Task<ParcelDto> UpdateAsync(int id, JsonPatchDocument<ParcelPatchModel> patchDoc)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (parcel is null)
        {
            throw new ParcelNotFoundException(id);
        }

        if (ParcelStatusRules.IsTerminal(parcel.Status))
        {
            throw new ParcelInTerminalStateException(parcel.Id, parcel.Status);
        }

        var originalStatus = parcel.Status;

        var patchModel = new ParcelPatchModel
        {
            Status = parcel.Status,
            Description = parcel.Description,
            ServiceType = parcel.ServiceType
        };

        try
        {
            patchDoc.ApplyTo(patchModel);
        }
        catch (Exception ex)
        {
            throw new ArgumentException(
                $"Invalid patch operation: {ex.Message}. " +
                "Only 'status', 'description', and 'serviceType' fields can be patched.",
                nameof(patchDoc),
                ex);
        }

        if (patchModel.Status.HasValue)
            parcel.Status = patchModel.Status.Value;
        if (patchModel.Description is not null)
            parcel.Description = patchModel.Description;
        if (patchModel.ServiceType.HasValue)
            parcel.ServiceType = patchModel.ServiceType.Value;

        // Validate status transition and create tracking event
        if (parcel.Status != originalStatus)
        {
            if (!ParcelStatusRules.CanTransition(originalStatus, parcel.Status))
            {
                var allowedStatuses = ParcelStatusRules.GetAllowedTransitions(originalStatus);
                throw new InvalidStatusTransitionException(
                    originalStatus,
                    parcel.Status,
                    allowedStatuses.ToArray());
            }

            var trackingEvent = new TrackingEvent
            {
                ParcelId = id,
                EventType = MapStatusToEventType(parcel.Status),
                Description = $"Status changed from {originalStatus} to {parcel.Status}",
                Timestamp = DateTimeOffset.UtcNow
            };
            _db.TrackingEvents.Add(trackingEvent);
        }

        parcel.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Updated parcel {ParcelId} with tracking number {TrackingNumber}",
            parcel.Id, parcel.TrackingNumber);

        return MapToParcelDto(parcel);
    }

    public async Task<PagedResultParcels> SearchParcelsAsync(ParcelSearchParams searchParams)
    {
        searchParams.PageSize = Math.Clamp(searchParams.PageSize, 1, 100);

        var query = _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .AsQueryable();

        query = ApplyFilters(query, searchParams);

        var totalCount = await query.CountAsync();

        query = ApplySorting(query, searchParams);

        query = ApplyCursor(query, searchParams);

        // Fetch one extra to detect next page
        var parcels = await query
            .Take(searchParams.PageSize + 1)
            .ToListAsync();

        return BuildPagedResult(parcels, searchParams, totalCount);
    }

    public async Task<ParcelDto> ReportExceptionAsync(int parcelId, ExceptionReason reason)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
        {
            throw new ParcelNotFoundException(parcelId);
        }

        if (!ParcelStatusRules.IsExceptionEligible(parcel.Status))
        {
            throw new InvalidParcelStatusException(
                parcelId,
                parcel.Status,
                $"Cannot report exception for parcel in {parcel.Status} status");
        }

        parcel.Status = ParcelStatus.Exception;
        parcel.DeliveryAttempts++;
        parcel.UpdatedAt = DateTimeOffset.UtcNow;

        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcel.Id,
            EventType = EventType.DeliveryAttempted,
            Description = $"Delivery exception: {reason}",
            DelayReason = reason.ToString(),
            Timestamp = DateTimeOffset.UtcNow,
            LocationCity = parcel.RecipientAddress?.City,
            LocationState = parcel.RecipientAddress?.State,
            LocationCountry = parcel.RecipientAddress?.CountryCode,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _db.TrackingEvents.Add(trackingEvent);
        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Reported exception for parcel {ParcelId} with tracking number {TrackingNumber}. Reason: {Reason}, Attempt: {Attempts}",
            parcel.Id, parcel.TrackingNumber, reason, parcel.DeliveryAttempts);

        return MapToParcelDto(parcel);
    }

    public async Task<ParcelDto> RetryDeliveryAsync(int parcelId, RetryDeliveryRequest request)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
        {
            throw new ParcelNotFoundException(parcelId);
        }

        if (parcel.Status != ParcelStatus.Exception)
        {
            throw new InvalidParcelStatusException(
                parcelId,
                parcel.Status,
                $"Cannot retry delivery for parcel in {parcel.Status} status. " +
                "Only parcels in Exception status can be retried.");
        }

        if (request.NewEstimatedDeliveryDate <= DateTimeOffset.UtcNow)
        {
            throw new ArgumentException(
                "New estimated delivery date must be in the future",
                nameof(request.NewEstimatedDeliveryDate));
        }

        if (parcel.DeliveryAttempts >= ParcelStatusRules.MaxDeliveryAttempts)
        {
            parcel.Status = ParcelStatus.Returned;
            parcel.UpdatedAt = DateTimeOffset.UtcNow;

            var returnEvent = new TrackingEvent
            {
                ParcelId = parcel.Id,
                EventType = EventType.Returned,
                Description = $"Parcel returned to sender after {ParcelStatusRules.MaxDeliveryAttempts} failed delivery attempts",
                Timestamp = DateTimeOffset.UtcNow,
                CreatedAt = DateTimeOffset.UtcNow
            };

            _db.TrackingEvents.Add(returnEvent);
            await _db.SaveChangesAsync();

            _logger.LogWarning(
                "Parcel {ParcelId} with tracking number {TrackingNumber} returned to sender after {Attempts} failed attempts",
                parcel.Id, parcel.TrackingNumber, parcel.DeliveryAttempts);

            throw new MaxDeliveryAttemptsReachedException(
                parcel.Id,
                ParcelStatusRules.MaxDeliveryAttempts);
        }

        parcel.Status = ParcelStatus.InTransit;
        parcel.EstimatedDeliveryDate = request.NewEstimatedDeliveryDate;
        parcel.UpdatedAt = DateTimeOffset.UtcNow;

        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcel.Id,
            EventType = EventType.InTransit,
            Description = $"Redelivery scheduled. New estimated delivery: {request.NewEstimatedDeliveryDate:yyyy-MM-dd}",
            Timestamp = DateTimeOffset.UtcNow,
            LocationCity = parcel.RecipientAddress?.City,
            LocationState = parcel.RecipientAddress?.State,
            LocationCountry = parcel.RecipientAddress?.CountryCode,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _db.TrackingEvents.Add(trackingEvent);
        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Scheduled redelivery for parcel {ParcelId} with tracking number {TrackingNumber}. New EDD: {EstimatedDeliveryDate}",
            parcel.Id, parcel.TrackingNumber, request.NewEstimatedDeliveryDate);

        return MapToParcelDto(parcel);
    }

    public async Task<List<ParcelDto>> GetExceptionParcelsAsync()
    {
        var parcels = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .Where(p => p.Status == ParcelStatus.Exception)
            .OrderBy(p => p.UpdatedAt)
            .ToListAsync();

        return parcels.Select(MapToParcelDto).ToList();
    }

    public async Task<EstimatedDeliveryDto> CalculateEstimatedDeliveryAsync(int parcelId)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
            throw new ParcelNotFoundException(parcelId);

        var estimate = _estimationService.Calculate(parcel);

        var isInternational = !string.Equals(
            parcel.ShipperAddress.CountryCode,
            parcel.RecipientAddress.CountryCode,
            StringComparison.OrdinalIgnoreCase);

        return new EstimatedDeliveryDto
        {
            EarliestDelivery = estimate.EarliestDelivery,
            LatestDelivery = estimate.LatestDelivery,
            Confidence = estimate.Confidence,
            ServiceType = parcel.ServiceType,
            IsInternational = isInternational,
            EarliestDeliveryTime = estimate.EarliestDeliveryTime,
            LatestDeliveryTime = estimate.LatestDeliveryTime,
            DeliveryTimeZoneId = estimate.DeliveryTimeZoneId,
            IsTimeSensitive = estimate.IsTimeSensitive
        };
    }

    public async Task<EstimatedDeliveryDto> RecalculateEstimatedDeliveryAsync(int parcelId)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.TrackingEvents.OrderByDescending(e => e.Timestamp))
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
            throw new ParcelNotFoundException(parcelId);

        var latestEvent = parcel.TrackingEvents.FirstOrDefault();
        var fromDate = latestEvent is not null
            ? DateOnly.FromDateTime(latestEvent.Timestamp.DateTime)
            : DateOnly.FromDateTime(DateTimeOffset.UtcNow.DateTime);

        var estimate = _estimationService.Recalculate(parcel, fromDate);

        // Use timezone-aware time if available, convert to UTC for PostgreSQL compatibility
        // PostgreSQL timestamp with time zone only accepts UTC offset (0)
        var estimatedDelivery = estimate.LatestDeliveryTime?.ToUniversalTime()
            ?? new DateTimeOffset(
                estimate.LatestDelivery.ToDateTime(TimeOnly.MinValue),
                TimeSpan.Zero);

        parcel.EstimatedDeliveryDate = estimatedDelivery;
        parcel.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();

        var isInternational = !string.Equals(
            parcel.ShipperAddress.CountryCode,
            parcel.RecipientAddress.CountryCode,
            StringComparison.OrdinalIgnoreCase);

        return new EstimatedDeliveryDto
        {
            EarliestDelivery = estimate.EarliestDelivery,
            LatestDelivery = estimate.LatestDelivery,
            Confidence = estimate.Confidence,
            ServiceType = parcel.ServiceType,
            IsInternational = isInternational,
            EarliestDeliveryTime = estimate.EarliestDeliveryTime,
            LatestDeliveryTime = estimate.LatestDeliveryTime,
            DeliveryTimeZoneId = estimate.DeliveryTimeZoneId,
            IsTimeSensitive = estimate.IsTimeSensitive
        };
    }

    private static IQueryable<Parcel> ApplyFilters(
        IQueryable<Parcel> query,
        ParcelSearchParams searchParams)
    {
        query = ApplyFilter(query,
            searchParams.Status.HasValue,
            p => p.Status == searchParams.Status!.Value);

        query = ApplyFilter(query,
            searchParams.ServiceType.HasValue,
            p => p.ServiceType == searchParams.ServiceType!.Value);

        query = ApplyFilter(query,
            searchParams.CreatedFrom.HasValue,
            p => p.CreatedAt >= searchParams.CreatedFrom!.Value);

        query = ApplyFilter(query,
            searchParams.CreatedTo.HasValue,
            p => p.CreatedAt <= searchParams.CreatedTo!.Value);

        query = ApplyFilter(query,
            !string.IsNullOrWhiteSpace(searchParams.City),
            p => p.ShipperAddress.City == searchParams.City ||
                 p.RecipientAddress.City == searchParams.City);

        query = ApplyFilter(query,
            !string.IsNullOrWhiteSpace(searchParams.Country),
            p => p.ShipperAddress.CountryCode == searchParams.Country ||
                 p.RecipientAddress.CountryCode == searchParams.Country);

        query = ApplyFilter(query,
            !string.IsNullOrWhiteSpace(searchParams.Keyword),
            p => p.TrackingNumber.ToLower().Contains(searchParams.Keyword.ToLower()) ||
                 (p.Description != null && p.Description.ToLower().Contains(searchParams.Keyword.ToLower())));

        return query;
    }

    private static IQueryable<Parcel> ApplyFilter(
        IQueryable<Parcel> query,
        bool shouldApply,
        Expression<Func<Parcel, bool>> predicate)
    {
        return shouldApply ? query.Where(predicate) : query;
    }

    private static IQueryable<Parcel> ApplySorting(
        IQueryable<Parcel> query,
        ParcelSearchParams searchParams)
    {
        var sortBy = searchParams.SortBy?.ToLower() ?? "createdat";

        query = (sortBy, searchParams.SortDescending) switch
        {
            ("createdat", true) => query
                .OrderByDescending(p => p.CreatedAt)
                .ThenByDescending(p => p.Id),
            ("createdat", false) => query
                .OrderBy(p => p.CreatedAt)
                .ThenBy(p => p.Id),
            ("estimateddeliverydate", true) => query
                .OrderByDescending(p => p.EstimatedDeliveryDate)
                .ThenByDescending(p => p.Id),
            ("estimateddeliverydate", false) => query
                .OrderBy(p => p.EstimatedDeliveryDate)
                .ThenBy(p => p.Id),
            ("status", true) => query
                .OrderByDescending(p => p.Status)
                .ThenByDescending(p => p.Id),
            ("status", false) => query
                .OrderBy(p => p.Status)
                .ThenBy(p => p.Id),
            _ => query
                .OrderByDescending(p => p.CreatedAt)
                .ThenByDescending(p => p.Id)
        };

        return query;
    }

    private static IQueryable<Parcel> ApplyCursor(
        IQueryable<Parcel> query,
        ParcelSearchParams searchParams)
    {
        if (string.IsNullOrEmpty(searchParams.Cursor))
            return query;

        if (!CursorHelper.TryDecode(searchParams.Cursor, out var cursorSortField, out var sortValue, out var lastId))
            return query;

        // Validate cursor sort field matches current request
        var currentSortField = searchParams.SortBy?.ToLower() ?? "createdat";
        if (!cursorSortField.Equals(currentSortField, StringComparison.OrdinalIgnoreCase))
            return query;

        switch (currentSortField)
        {
            case "createdat":
                if (DateTimeOffset.TryParse(sortValue, out var createdAt))
                {
                    query = searchParams.SortDescending
                        ? query.Where(p =>
                            p.CreatedAt < createdAt ||
                            (p.CreatedAt == createdAt && p.Id < lastId))
                        : query.Where(p =>
                            p.CreatedAt > createdAt ||
                            (p.CreatedAt == createdAt && p.Id > lastId));
                }
                break;

            case "estimateddeliverydate":
                if (DateTimeOffset.TryParse(sortValue, out var estimatedDelivery))
                {
                    query = searchParams.SortDescending
                        ? query.Where(p =>
                            p.EstimatedDeliveryDate < estimatedDelivery ||
                            (p.EstimatedDeliveryDate == estimatedDelivery && p.Id < lastId))
                        : query.Where(p =>
                            p.EstimatedDeliveryDate > estimatedDelivery ||
                            (p.EstimatedDeliveryDate == estimatedDelivery && p.Id > lastId));
                }
                break;

            case "status":
                if (Enum.TryParse<ParcelStatus>(sortValue, out var status))
                {
                    query = searchParams.SortDescending
                        ? query.Where(p =>
                            p.Status < status ||
                            (p.Status == status && p.Id < lastId))
                        : query.Where(p =>
                            p.Status > status ||
                            (p.Status == status && p.Id > lastId));
                }
                break;
        }

        return query;
    }

    private PagedResultParcels BuildPagedResult(
        List<Parcel> parcels,
        ParcelSearchParams searchParams,
        int totalCount)
    {
        // Fetch pageSize + 1 to detect if there's a next page
        var hasNextPage = parcels.Count > searchParams.PageSize;

        var items = parcels
            .Take(searchParams.PageSize)
            .Select(MapToParcelDto)
            .ToList();

        string? nextCursor = null;
        if (hasNextPage && items.Count > 0)
        {
            var lastItem = parcels[searchParams.PageSize - 1];
            var sortField = searchParams.SortBy?.ToLower() ?? "createdat";

            var sortValue = sortField switch
            {
                "createdat" => lastItem.CreatedAt.ToString("O"),
                "estimateddeliverydate" => lastItem.EstimatedDeliveryDate?.ToString("O") ?? string.Empty,
                "status" => lastItem.Status.ToString(),
                _ => lastItem.CreatedAt.ToString("O")
            };

            nextCursor = CursorHelper.Encode(sortField, sortValue, lastItem.Id);
        }

        return new DTOs.Parcels.PagedResult<ParcelDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageSize = searchParams.PageSize,
            Cursor = searchParams.Cursor,
            NextCursor = nextCursor,
            HasNextPage = hasNextPage
        };
    }

    private static EventType MapStatusToEventType(ParcelStatus status)
    {
        return status switch
        {
            ParcelStatus.LabelCreated => EventType.LabelCreated,
            ParcelStatus.PickedUp => EventType.PickedUp,
            ParcelStatus.InTransit => EventType.InTransit,
            ParcelStatus.OutForDelivery => EventType.OutForDelivery,
            ParcelStatus.Delivered => EventType.Delivered,
            ParcelStatus.Exception => EventType.Exception,
            ParcelStatus.Returned => EventType.Returned,
            _ => EventType.LabelCreated
        };
    }

    private async Task ValidateAddressesAsync(RegisterParcelRequest request)
    {
        var shipperAddress = await _db.Addresses
            .FindAsync(request.ShipperAddressId);

        if (shipperAddress is null)
            throw new AddressNotFoundException(request.ShipperAddressId);

        var recipientAddress = await _db.Addresses
            .FindAsync(request.RecipientAddressId);

        if (recipientAddress is null)
            throw new AddressNotFoundException(request.RecipientAddressId);
    }

    private static void ValidateContentItems(RegisterParcelRequest request)
    {
        var hsCodeRegex = new Regex(@"^\d{4}\.\d{2}$");

        if (request.ContentItems is null || request.ContentItems.Count == 0)
            throw new ArgumentException(
                "At least one content item must be declared for customs compliance.",
                nameof(request.ContentItems));

        foreach (var item in request.ContentItems)
        {
            if (!hsCodeRegex.IsMatch(item.HsCode))
                throw new ArgumentException(
                    $"HS code '{item.HsCode}' does not match the required format XXXX.XX.",
                    nameof(request.ContentItems));

            if (item.Quantity <= 0)
                throw new ArgumentException(
                    $"Content item '{item.Description}' must have a quantity greater than zero.",
                    nameof(request.ContentItems));

            if (item.CountryOfOrigin.Length != 2)
                throw new ArgumentException(
                    $"Country of origin '{item.CountryOfOrigin}' must be a 2-letter ISO 3166-1 alpha-2 code.",
                    nameof(request.ContentItems));
        }
    }

    private static ParcelDto MapToParcelDto(Parcel parcel)
    {
        return new ParcelDto
        {
            Id = parcel.Id,
            TrackingNumber = parcel.TrackingNumber,
            ShipperAddress = parcel.ShipperAddress.ToDto(),
            RecipientAddress = parcel.RecipientAddress.ToDto(),
            ServiceType = parcel.ServiceType,
            Status = parcel.Status,
            Description = parcel.Description ?? string.Empty,
            Weight = new WeightDto
            {
                Value = parcel.Weight,
                Unit = parcel.WeightUnit
            },
            Dimensions = new DimensionsDto
            {
                Length = parcel.Length,
                Width = parcel.Width,
                Height = parcel.Height,
                Unit = parcel.DimensionUnit
            },
            DeclaredValue = new DeclaredValueDto
            {
                Amount = parcel.DeclaredValue,
                Currency = parcel.Currency
            },
            ContentItems = parcel.ContentItems.Select(MapToContentItemDto).ToList(),
            EstimatedDeliveryDate = parcel.EstimatedDeliveryDate ?? DateTimeOffset.MinValue,
            DeliveredAt = parcel.ActualDeliveryDate,
            CreatedAt = parcel.CreatedAt
        };
    }

    private static ContentItemDto MapToContentItemDto(ParcelContentItem item)
    {
        return new ContentItemDto
        {
            HsCode = item.HsCode,
            Description = item.Description,
            Quantity = item.Quantity,
            UnitValue = item.UnitValue,
            Currency = item.Currency,
            Weight = item.Weight,
            WeightUnit = item.WeightUnit,
            CountryOfOrigin = item.CountryOfOrigin
        };
    }

    private static ParcelTrackingDto MapToTrackingDto(Parcel parcel)
    {
        return new ParcelTrackingDto
        {
            TrackingNumber = parcel.TrackingNumber,
            Status = parcel.Status,
            RecipientCity = parcel.RecipientAddress.City,
            RecipientState = parcel.RecipientAddress.State,
            Weight = parcel.Weight,
            WeightUnit = parcel.WeightUnit,
            CreatedAt = parcel.CreatedAt,
            DeliveredAt = parcel.ActualDeliveryDate,
            TrackingEvents = parcel.TrackingEvents
                .OrderBy(e => e.Timestamp)
                .Select(MapToTrackingEventDto)
                .ToList()
        };
    }

    private static TrackingEventDto MapToTrackingEventDto(TrackingEvent evt)
    {
        return new TrackingEventDto
        {
            Id = evt.Id,
            EventType = evt.EventType,
            Description = evt.Description,
            LocationCity = evt.LocationCity,
            LocationState = evt.LocationState,
            LocationCountry = evt.LocationCountry,
            Timestamp = evt.Timestamp
        };
    }
}
