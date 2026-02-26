using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.DeliveryConfirmations;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class DeliveryConfirmationService : IDeliveryConfirmationService
{
    private readonly IParcelTrackingDbContext _db;

    public DeliveryConfirmationService(IParcelTrackingDbContext db)
    {
        _db = db;
    }

    public async Task<DeliveryConfirmationDto> CreateAsync(
        int parcelId,
        CreateDeliveryConfirmationRequest request)
    {
        var parcel = await _db.Parcels
            .Include(p => p.RecipientAddress)
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
            throw new InvalidOperationException($"Parcel with ID '{parcelId}' not found.");

        if (parcel.Status != ParcelStatus.InTransit &&
            parcel.Status != ParcelStatus.OutForDelivery)
        {
            throw new InvalidOperationException(
                $"Cannot confirm delivery. Parcel status is '{parcel.Status}'. " +
                "Parcel must be in 'InTransit' or 'OutForDelivery' status.");
        }

        var existingConfirmation = await _db.DeliveryConfirmations
            .AnyAsync(dc => dc.ParcelId == parcel.Id);

        if (existingConfirmation)
        {
            throw new InvalidOperationException(
                "Delivery confirmation already exists for this parcel.");
        }

        var confirmation = new DeliveryConfirmation
        {
            ParcelId = parcel.Id,
            ReceivedBy = request.ReceivedBy,
            DeliveryLocation = request.DeliveryLocation,
            SignatureImage = request.SignatureImage,
            DeliveredAt = request.DeliveredAt,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcel.Id,
            EventType = EventType.Delivered,
            Timestamp = request.DeliveredAt,
            Description = $"Delivered to {request.ReceivedBy} at {request.DeliveryLocation}",
            LocationCity = parcel.RecipientAddress?.City,
            LocationState = parcel.RecipientAddress?.State,
            LocationCountry = parcel.RecipientAddress?.CountryCode,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _db.DeliveryConfirmations.Add(confirmation);
        _db.TrackingEvents.Add(trackingEvent);

        parcel.Status = ParcelStatus.Delivered;
        parcel.ActualDeliveryDate = request.DeliveredAt;
        parcel.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();

        return new DeliveryConfirmationDto
        {
            Id = confirmation.Id,
            TrackingNumber = parcel.TrackingNumber,
            ReceivedBy = confirmation.ReceivedBy,
            DeliveryLocation = confirmation.DeliveryLocation,
            HasSignature = confirmation.SignatureImage is not null,
            DeliveredAt = confirmation.DeliveredAt,
            CreatedAt = confirmation.CreatedAt
        };
    }
}
