namespace ParcelTracking.Application.DTOs.Analytics;

public class ExceptionReasonDto
{
    public string Reason { get; set; } = string.Empty;
    public int Count { get; set; }
    public double Percentage { get; set; }
}
