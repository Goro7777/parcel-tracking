using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public class ParcelTrackingDto
{
    public string TrackingNumber { get; set; } = string.Empty;
    public ParcelStatus Status { get; set; }
    public string RecipientCity { get; set; } = string.Empty;
    public string RecipientState { get; set; } = string.Empty;
    public decimal Weight { get; set; }
    public WeightUnit WeightUnit { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public List<TrackingEventDto> TrackingEvents { get; set; } = new();
}
