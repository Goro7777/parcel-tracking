using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public class ContentItemDto
{
    public string HsCode { get; set; } = string.Empty;       // Format: XXXX.XX
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitValue { get; set; }
    public string Currency { get; set; } = "USD";             // ISO 4217
    public decimal Weight { get; set; }
    public WeightUnit WeightUnit { get; set; }
    public string CountryOfOrigin { get; set; } = string.Empty; // ISO 3166-1 alpha-2
}
