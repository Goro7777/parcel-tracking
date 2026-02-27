namespace ParcelTracking.Application.DTOs.Parcels;

public class RetryDeliveryRequest
{
    public DateTimeOffset NewEstimatedDeliveryDate { get; set; }
}
