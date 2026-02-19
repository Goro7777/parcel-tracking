using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public class WeightDto
{
    public decimal Value { get; set; }
    public WeightUnit Unit { get; set; }
}
