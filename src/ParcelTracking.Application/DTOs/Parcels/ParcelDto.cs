using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public class ParcelDto
{
    public int Id { get; set; }
    public string TrackingNumber { get; set; } = string.Empty;
    public AddressDto ShipperAddress { get; set; } = null!;
    public AddressDto RecipientAddress { get; set; } = null!;
    public ServiceType ServiceType { get; set; }
    public ParcelStatus Status { get; set; }
    public string Description { get; set; } = string.Empty;
    public WeightDto Weight { get; set; } = null!;
    public DimensionsDto Dimensions { get; set; } = null!;
    public DeclaredValueDto DeclaredValue { get; set; } = null!;
    public List<ContentItemDto> ContentItems { get; set; } = new();
    public DateTimeOffset EstimatedDeliveryDate { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
