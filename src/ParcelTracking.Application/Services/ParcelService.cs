using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Helpers;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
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

    public async Task<ParcelResponse> RegisterAsync(RegisterParcelRequest request)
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

        return MapToResponse(parcel);
    }

    private async Task ValidateAddressesAsync(RegisterParcelRequest request)
    {
        var shipperAddress = await _db.Addresses
            .FindAsync(request.ShipperAddressId);

        if (shipperAddress is null)
            throw new ArgumentException(
                $"Shipper address with ID {request.ShipperAddressId} not found.",
                nameof(request.ShipperAddressId));

        var recipientAddress = await _db.Addresses
            .FindAsync(request.RecipientAddressId);

        if (recipientAddress is null)
            throw new ArgumentException(
                $"Recipient address with ID {request.RecipientAddressId} not found.",
                nameof(request.RecipientAddressId));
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

    private static ParcelResponse MapToResponse(Parcel parcel)
    {
        return new ParcelResponse
        {
            Id = parcel.Id,
            TrackingNumber = parcel.TrackingNumber,
            ShipperAddressId = parcel.ShipperAddressId,
            RecipientAddressId = parcel.RecipientAddressId,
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
            ContentItems = parcel.ContentItems.Select(ci => new ContentItemDto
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
            EstimatedDeliveryDate = parcel.EstimatedDeliveryDate ?? DateTimeOffset.MinValue,
            CreatedAt = parcel.CreatedAt
        };
    }
}
