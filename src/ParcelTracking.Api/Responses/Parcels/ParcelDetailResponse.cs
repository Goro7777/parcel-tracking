using ParcelTracking.Domain.Enums;
using ParcelTracking.Api.Responses.Addresses;

namespace ParcelTracking.Api.Responses.Parcels;

public class ParcelDetailResponse
{
    public int Id { get; set; }
    public string TrackingNumber { get; set; } = string.Empty;
    public ParcelStatus Status { get; set; }
    public ServiceType ServiceType { get; set; }
    public decimal Weight { get; set; }
    public WeightUnit WeightUnit { get; set; }
    public string Description { get; set; } = string.Empty;

    public AddressResponse ShipperAddress { get; set; } = null!;
    public AddressResponse RecipientAddress { get; set; } = null!;
    public List<ContentItemResponse> ContentItems { get; set; } = new();

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public int DaysInTransit { get; set; }
    public bool IsDelivered { get; set; }
}
