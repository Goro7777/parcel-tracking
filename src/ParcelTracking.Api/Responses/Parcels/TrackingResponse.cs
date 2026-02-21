using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Api.Responses.Parcels;

public class TrackingResponse
{
    public string TrackingNumber { get; set; } = string.Empty;
    public ParcelStatus Status { get; set; }
    public string RecipientCity { get; set; } = string.Empty;
    public string RecipientState { get; set; } = string.Empty;
    public decimal Weight { get; set; }
    public WeightUnit WeightUnit { get; set; }
    public DateTimeOffset ShippedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public int DaysInTransit { get; set; }
    public bool IsDelivered { get; set; }
}
