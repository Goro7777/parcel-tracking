using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Helpers;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class ParcelService : IParcelService
{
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
        // Step 1: Validate that referenced addresses exist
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

        // Step 2: Generate tracking number
        var trackingNumber = TrackingNumberGenerator.Generate();

        // Step 3: Calculate estimated delivery
        var now = DateTimeOffset.UtcNow;
        var estimatedDelivery = DeliveryEstimator
            .EstimateDeliveryDate(request.ServiceType, now);

        // Step 4: Create the parcel entity with initial tracking event
        var parcel = new Parcel
        {
            TrackingNumber = trackingNumber,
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

        // Step 5: Persist parcel and related entities in a single transaction
        _db.Parcels.Add(parcel);
        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Registered parcel {TrackingNumber} with ID {ParcelId}",
            parcel.TrackingNumber, parcel.Id);

        // Step 6: Return the response
        return MapToResponse(parcel);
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
