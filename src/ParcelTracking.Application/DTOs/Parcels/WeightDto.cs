namespace ParcelTracking.Application.DTOs.Parcels;

public class WeightDto
{
    public decimal Value { get; set; }
    public string Unit { get; set; } = string.Empty; // "kg", "lb"
}
