using ParcelTracking.Application.Enums;

namespace ParcelTracking.Application.DTOs.DeliveryEstimation;

public class DeliveryEstimateResult
{
    public DateOnly EarliestDelivery { get; init; }
    public DateOnly LatestDelivery { get; init; }
    public DeliveryConfidenceLevel Confidence { get; init; }
}
