using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Api.Responses.Parcels;

public class ContentItemResponse
{
    public string HsCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitValue { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal Weight { get; set; }
    public WeightUnit WeightUnit { get; set; }
    public string CountryOfOrigin { get; set; } = string.Empty;
}
