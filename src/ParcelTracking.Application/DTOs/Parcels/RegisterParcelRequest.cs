using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

/// <summary>
/// Request to register a new parcel in the tracking system.
/// </summary>
public class RegisterParcelRequest
{
    /// <summary>
    /// ID of the shipper's address.
    /// </summary>
    /// <example>1</example>
    public int ShipperAddressId { get; set; }

    /// <summary>
    /// ID of the recipient's address.
    /// </summary>
    /// <example>2</example>
    public int RecipientAddressId { get; set; }

    /// <summary>
    /// Service level for delivery (Economy, Standard, Express, Overnight).
    /// </summary>
    /// <example>Standard</example>
    public ServiceType ServiceType { get; set; }

    /// <summary>
    /// Optional description of the parcel contents.
    /// </summary>
    /// <example>Electronics shipment</example>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Weight of the parcel.
    /// </summary>
    public WeightDto Weight { get; set; } = null!;

    /// <summary>
    /// Dimensions of the parcel.
    /// </summary>
    public DimensionsDto Dimensions { get; set; } = null!;

    /// <summary>
    /// Declared value for insurance purposes.
    /// </summary>
    public DeclaredValueDto DeclaredValue { get; set; } = null!;

    /// <summary>
    /// List of items in the parcel for customs declaration.
    /// </summary>
    public List<ContentItemDto> ContentItems { get; set; } = new();
}
