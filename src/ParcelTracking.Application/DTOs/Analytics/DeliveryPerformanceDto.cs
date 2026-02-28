namespace ParcelTracking.Application.DTOs.Analytics;

public class DeliveryPerformanceDto
{
    public DateTimeOffset From { get; set; }
    public DateTimeOffset To { get; set; }
    public int TotalParcels { get; set; }
    public int Delivered { get; set; }
    public int InTransit { get; set; }
    public int Exceptions { get; set; }
    public double AverageDeliveryTimeHours { get; set; }
    public double OnTimePercentage { get; set; }
}
