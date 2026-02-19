namespace ParcelTracking.Application.DTOs.Parcels;

public class DimensionsDto
{
    public decimal Length { get; set; }
    public decimal Width { get; set; }
    public decimal Height { get; set; }
    public string Unit { get; set; } = string.Empty; // "cm", "in"
}
