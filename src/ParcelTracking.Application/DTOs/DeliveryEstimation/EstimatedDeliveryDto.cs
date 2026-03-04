using ParcelTracking.Application.Enums;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.DeliveryEstimation;

public class EstimatedDeliveryDto
{
    public DateOnly EarliestDelivery { get; init; }
    public DateOnly LatestDelivery { get; init; }
    public DeliveryConfidenceLevel Confidence { get; init; }
    public ServiceType ServiceType { get; init; }
    public bool IsInternational { get; init; }

    // Time-sensitive delivery fields
    public DateTimeOffset? EarliestDeliveryTime { get; init; }
    public DateTimeOffset? LatestDeliveryTime { get; init; }
    public string? DeliveryTimeZoneId { get; init; }
    public bool IsTimeSensitive { get; init; }
}
