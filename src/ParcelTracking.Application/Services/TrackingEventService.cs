using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Domain.Exceptions;
using ParcelTracking.Domain.Rules;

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
            throw new ParcelNotFoundException(parcelId);

        var latestEvent = await _context.TrackingEvents
            .Where(e => e.ParcelId == parcelId)
            .OrderByDescending(e => e.Timestamp)
            .FirstOrDefaultAsync();

        if (latestEvent is not null && request.Timestamp < latestEvent.Timestamp)
            throw new InvalidOperationException(
                $"Event timestamp {request.Timestamp:O} is earlier than the most recent event at {latestEvent.Timestamp:O}. " +
                "Events must be in chronological order.");

        var newStatus = request.EventType switch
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

        if (newStatus != parcel.Status && !ParcelStatusRules.CanTransition(parcel.Status, newStatus))
        {
            var allowedStatuses = ParcelStatusRules.GetAllowedTransitions(parcel.Status).ToArray();
            throw new InvalidStatusTransitionException(
                parcel.Status,
                newStatus,
                allowedStatuses);
        }

        var trackingEvent = new TrackingEvent
        {
            ParcelId = parcelId,
            Timestamp = request.Timestamp,
            EventType = request.EventType,
            Description = request.Description,
            LocationCity = request.LocationCity,
            LocationState = request.LocationState,
            LocationCountry = request.LocationCountry,
            DelayReason = request.DelayReason,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _context.TrackingEvents.Add(trackingEvent);

        parcel.Status = newStatus;

        await _context.SaveChangesAsync();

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
            DelayReason = trackingEvent.DelayReason,
            CreatedAt = trackingEvent.CreatedAt
        };
    }

    public async Task<List<TrackingEventDto>> GetByParcelIdAsync(int parcelId, DateTimeOffset? from = null, DateTimeOffset? to = null)
    {
        var parcelExists = await _context.Parcels
            .AnyAsync(p => p.Id == parcelId);

        if (!parcelExists)
            throw new ParcelNotFoundException(parcelId);

        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ArgumentException("The 'from' date cannot be later than the 'to' date.");

        var query = _context.TrackingEvents
            .Where(e => e.ParcelId == parcelId)
            .AsQueryable();

        if (from.HasValue)
            query = query.Where(e => e.Timestamp >= from.Value);

        if (to.HasValue)
            query = query.Where(e => e.Timestamp <= to.Value);

        var events = await query
            .OrderBy(e => e.Timestamp)
            .Select(e => new TrackingEventDto
            {
                Id = e.Id,
                ParcelId = e.ParcelId,
                Timestamp = e.Timestamp,
                EventType = e.EventType,
                Description = e.Description,
                LocationCity = e.LocationCity,
                LocationState = e.LocationState,
                LocationCountry = e.LocationCountry,
                DelayReason = e.DelayReason,
                CreatedAt = e.CreatedAt
            })
            .ToListAsync();

        return events;
    }
}
