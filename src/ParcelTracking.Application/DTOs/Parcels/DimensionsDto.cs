using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public class DimensionsDto
{
    public decimal Length { get; set; }
    public decimal Width { get; set; }
    public decimal Height { get; set; }
    public DimensionUnit Unit { get; set; }
}
