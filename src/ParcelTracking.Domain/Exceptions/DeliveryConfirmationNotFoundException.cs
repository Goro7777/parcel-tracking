namespace ParcelTracking.Domain.Exceptions;

public class DeliveryConfirmationNotFoundException : Exception
{
    public string TrackingNumber { get; }

    public DeliveryConfirmationNotFoundException(string trackingNumber)
        : base($"No delivery confirmation exists for parcel '{trackingNumber}'.")
    {
        TrackingNumber = trackingNumber;
    }
}
