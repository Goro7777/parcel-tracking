using System.ComponentModel.DataAnnotations;

namespace ParcelTracking.Application.DTOs.DeliveryConfirmations;

public class CreateDeliveryConfirmationRequest
{
    public required string ReceivedBy { get; init; }

    public required string DeliveryLocation { get; init; }

    public string? SignatureImage { get; init; }

    public required DateTimeOffset DeliveredAt { get; init; }
}
