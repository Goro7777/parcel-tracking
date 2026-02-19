namespace ParcelTracking.Application.DTOs.Parcels;

public class DeclaredValueDto
{
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty; // "USD", "EUR"
}
