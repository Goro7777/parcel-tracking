using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.DeliveryConfirmations;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Domain.Exceptions;
using ParcelTracking.Domain.Rules;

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
            throw new ParcelNotFoundException(parcelId);

        var existingConfirmation = await _db.DeliveryConfirmations
            .AnyAsync(dc => dc.ParcelId == parcel.Id);

        if (existingConfirmation)
        {
            throw new InvalidOperationException(
                "Delivery confirmation already exists for this parcel.");
        }

        if (!ParcelStatusRules.CanTransition(parcel.Status, ParcelStatus.Delivered))
        {
            var allowedStatuses = ParcelStatusRules.GetAllowedTransitions(parcel.Status);
            throw new InvalidParcelStatusException(
                parcel.Id,
                parcel.Status,
                $"Cannot confirm delivery from status '{parcel.Status}'. " +
                $"Allowed transitions: {string.Join(", ", allowedStatuses)}.");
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

    public async Task<DeliveryConfirmationDto> CreateByTrackingNumberAsync(
        string trackingNumber,
        CreateDeliveryConfirmationRequest request)
    {
        var parcel = await _db.Parcels
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel is null)
            throw new ParcelNotFoundException(trackingNumber);

        return await CreateAsync(parcel.Id, request);
    }

    public async Task<DeliveryConfirmationDetailDto> GetDetailByParcelIdAsync(int parcelId)
    {
        var parcel = await _db.Parcels
            .Include(p => p.DeliveryConfirmation)
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
            throw new ParcelNotFoundException(parcelId);

        if (parcel.DeliveryConfirmation is null)
            throw new DeliveryConfirmationNotFoundException(parcel.TrackingNumber);

        var confirmation = parcel.DeliveryConfirmation;

        var isOnTime = parcel.EstimatedDeliveryDate.HasValue &&
            confirmation.DeliveredAt.Date <= parcel.EstimatedDeliveryDate.Value.Date;

        return new DeliveryConfirmationDetailDto
        {
            Id = confirmation.Id,
            TrackingNumber = parcel.TrackingNumber,
            ReceivedBy = confirmation.ReceivedBy ?? string.Empty,
            DeliveryLocation = confirmation.DeliveryLocation ?? string.Empty,
            SignatureImage = confirmation.SignatureImage,
            DeliveredAt = confirmation.DeliveredAt,
            EstimatedDeliveryDate = parcel.EstimatedDeliveryDate,
            IsOnTime = isOnTime,
            CreatedAt = confirmation.CreatedAt
        };
    }

    public async Task<DeliveryConfirmationDetailDto> GetDetailByTrackingNumberAsync(string trackingNumber)
    {
        var parcel = await _db.Parcels
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel is null)
            throw new ParcelNotFoundException(trackingNumber);

        return await GetDetailByParcelIdAsync(parcel.Id);
    }
}
