namespace ParcelTracking.Application.DTOs.DeliveryConfirmations;

public class DeliveryConfirmationDto
{
    public int Id { get; init; }
    public string TrackingNumber { get; init; } = string.Empty;
    public string ReceivedBy { get; init; } = string.Empty;
    public string DeliveryLocation { get; init; } = string.Empty;
    public bool HasSignature { get; init; }
    public DateTimeOffset DeliveredAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
