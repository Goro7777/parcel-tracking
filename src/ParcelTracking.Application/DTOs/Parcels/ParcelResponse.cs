namespace ParcelTracking.Application.DTOs.Parcels;

public class ParcelResponse
{
    public int Id { get; set; }
    public string TrackingNumber { get; set; } = string.Empty;
    public int ShipperAddressId { get; set; }
    public int RecipientAddressId { get; set; }
    public string ServiceType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public WeightDto Weight { get; set; } = null!;
    public DimensionsDto Dimensions { get; set; } = null!;
    public DeclaredValueDto DeclaredValue { get; set; } = null!;
    public List<ContentItemDto> ContentItems { get; set; } = new();
    public DateTime EstimatedDeliveryDate { get; set; }
    public DateTime CreatedAt { get; set; }
}
