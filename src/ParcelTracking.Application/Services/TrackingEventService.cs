using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class TrackingEventService : ITrackingEventService
{
    private readonly IParcelTrackingDbContext _context;

    public TrackingEventService(IParcelTrackingDbContext context)
    {
        _context = context;
    }

    public async Task<TrackingEventDto> CreateAsync(int parcelId, CreateTrackingEventRequest request)
    {
        var parcel = await _context.Parcels
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
            throw new KeyNotFoundException($"Parcel with ID {parcelId} not found.");

        var latestEvent = await _context.TrackingEvents
            .Where(e => e.ParcelId == parcelId)
            .OrderByDescending(e => e.Timestamp)
            .FirstOrDefaultAsync();

        if (latestEvent is not null && request.Timestamp < latestEvent.Timestamp)
            throw new InvalidOperationException(
                $"Event timestamp {request.Timestamp:O} is earlier than the most recent event at {latestEvent.Timestamp:O}. " +
                "Events must be in chronological order.");

        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcelId,
            Timestamp = request.Timestamp,
            EventType = request.EventType,
            Description = request.Description,
            LocationCity = request.LocationCity,
            LocationState = request.LocationState,
            LocationCountry = request.LocationCountry,
            DelayReason = request.DelayReason
        };

        _context.TrackingEvents.Add(trackingEvent);

        parcel.Status = request.EventType switch
        {
            EventType.LabelCreated => ParcelStatus.LabelCreated,
            EventType.PickedUp => ParcelStatus.PickedUp,
            EventType.ArrivedAtFacility => ParcelStatus.InTransit,
            EventType.DepartedFacility => ParcelStatus.InTransit,
            EventType.InTransit => ParcelStatus.InTransit,
            EventType.OutForDelivery => ParcelStatus.OutForDelivery,
            EventType.Delivered => ParcelStatus.Delivered,
            EventType.DeliveryAttempted => ParcelStatus.OutForDelivery,
            EventType.Exception => ParcelStatus.Exception,
            EventType.Returned => ParcelStatus.Returned,
            _ => parcel.Status
        };

        await _context.SaveChangesAsync(CancellationToken.None);

        return new TrackingEventDto
        {
            Id = trackingEvent.Id,
            ParcelId = trackingEvent.ParcelId,
            Timestamp = trackingEvent.Timestamp,
            EventType = trackingEvent.EventType,
            Description = trackingEvent.Description,
            LocationCity = trackingEvent.LocationCity,
            LocationState = trackingEvent.LocationState,
            LocationCountry = trackingEvent.LocationCountry,
            DelayReason = trackingEvent.DelayReason
        };
    }

    public Task<List<TrackingEventDto>> GetByParcelIdAsync(int parcelId)
    {
        throw new NotImplementedException();
    }
}
