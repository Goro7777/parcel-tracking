using ParcelTracking.Application.Enums;

namespace ParcelTracking.Application.DTOs.DeliveryEstimation;

public record DeliveryEstimateResult
{
    // Date-only window (always populated)
    public DateOnly EarliestDelivery { get; init; }
    public DateOnly LatestDelivery { get; init; }
    public DeliveryConfidenceLevel Confidence { get; init; }

    // Time-specific window (populated when time-sensitive)
    public DateTimeOffset? EarliestDeliveryTime { get; init; }
    public DateTimeOffset? LatestDeliveryTime { get; init; }
    public string? DeliveryTimeZoneId { get; init; }  // IANA: "America/Chicago"
    public bool IsTimeSensitive { get; init; }
}
