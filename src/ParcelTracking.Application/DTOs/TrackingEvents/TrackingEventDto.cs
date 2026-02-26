using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.TrackingEvents;

public class TrackingEventDto
{
    public int Id { get; set; }
    public int ParcelId { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public EventType EventType { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? LocationCity { get; set; }
    public string? LocationState { get; set; }
    public string? LocationCountry { get; set; }
    public string? DelayReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
