namespace ParcelTracking.Domain.Exceptions;

public class MaxDeliveryAttemptsReachedException : Exception
{
    public int ParcelId { get; }
    public int DeliveryAttempts { get; }
    public int MaxAttempts { get; }

    public MaxDeliveryAttemptsReachedException(int parcelId, int deliveryAttempts, int maxAttempts)
        : base($"Maximum delivery attempts ({maxAttempts}) reached for parcel {parcelId}. Parcel has been returned to sender.")
    {
        ParcelId = parcelId;
        DeliveryAttempts = deliveryAttempts;
        MaxAttempts = maxAttempts;
    }
}
