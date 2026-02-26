namespace ParcelTracking.Application.DTOs.DeliveryConfirmations;

public class DeliveryConfirmationDetailDto
{
    public int Id { get; init; }
    public string TrackingNumber { get; init; } = string.Empty;
    public string ReceivedBy { get; init; } = string.Empty;
    public string DeliveryLocation { get; init; } = string.Empty;
    public string? SignatureImage { get; init; }
    public DateTimeOffset DeliveredAt { get; init; }
    public DateTimeOffset? EstimatedDeliveryDate { get; init; }
    public bool IsOnTime { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
