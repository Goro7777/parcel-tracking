using Microsoft.AspNetCore.JsonPatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Helpers;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Domain.Exceptions;
using ParcelTracking.Domain.Rules;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace ParcelTracking.Application.Services;

public partial class ParcelService : IParcelService
{
    private const int MaxTrackingNumberRetries = 3;

    private readonly IParcelTrackingDbContext _db;
    private readonly ILogger<ParcelService> _logger;

    public ParcelService(
        IParcelTrackingDbContext db,
        ILogger<ParcelService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<ParcelDto> RegisterAsync(RegisterParcelRequest request)
    {
        await ValidateAddressesAsync(request);

        ValidateContentItems(request);

        var now = DateTimeOffset.UtcNow;
        var estimatedDelivery = DeliveryEstimator
            .EstimateDeliveryDate(request.ServiceType, now);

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
            EstimatedDeliveryDate = estimatedDelivery,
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

        return MapToParcelDto(savedParcel!);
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

        patchDoc.ApplyTo(patchModel);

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

    public async Task<List<ParcelDto>> SearchParcelsAsync(ParcelSearchParams searchParams)
    {
        var query = _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .AsQueryable();

        query = ApplyFilters(query, searchParams);

        var parcels = await query.ToListAsync();

        return parcels.Select(MapToParcelDto).ToList();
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
                 p.Description.ToLower().Contains(searchParams.Keyword.ToLower()));

        return query;
    }

    private static IQueryable<Parcel> ApplyFilter(
        IQueryable<Parcel> query,
        bool shouldApply,
        Expression<Func<Parcel, bool>> predicate)
    {
        return shouldApply ? query.Where(predicate) : query;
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
            ShipperAddress = MapToAddressDto(parcel.ShipperAddress),
            RecipientAddress = MapToAddressDto(parcel.RecipientAddress),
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

    private static AddressDto MapToAddressDto(Address address)
    {
        return new AddressDto
        {
            Id = address.Id,
            Street1 = address.Street1,
            Street2 = address.Street2,
            City = address.City,
            State = address.State,
            PostalCode = address.PostalCode,
            CountryCode = address.CountryCode,
            IsResidential = address.IsResidential,
            ContactName = address.ContactName,
            CompanyName = address.CompanyName,
            Phone = address.Phone,
            Email = address.Email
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
