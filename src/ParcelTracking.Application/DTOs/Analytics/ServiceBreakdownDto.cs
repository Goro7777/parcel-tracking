namespace ParcelTracking.Application.DTOs.Analytics;

public class ServiceBreakdownDto
{
    public string ServiceType { get; set; } = string.Empty;
    public int Count { get; set; }
    public double AverageDeliveryTimeHours { get; set; }
}
