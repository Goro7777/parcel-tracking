using ParcelTracking.Application.DTOs.TrackingEvents;

namespace ParcelTracking.Application.Services;

public interface ITrackingEventService
{
    Task<TrackingEventDto> CreateAsync(int parcelId, CreateTrackingEventRequest request);
    Task<List<TrackingEventDto>> GetByParcelIdAsync(int parcelId, DateTimeOffset? from = null, DateTimeOffset? to = null);
}
