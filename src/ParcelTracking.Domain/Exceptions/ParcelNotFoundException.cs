namespace ParcelTracking.Domain.Exceptions;

public class ParcelNotFoundException : Exception
{
    public int? ParcelId { get; }
    public string? TrackingNumber { get; }

    public ParcelNotFoundException(int id)
        : base($"No parcel exists with ID '{id}'.")
    {
        ParcelId = id;
    }

    public ParcelNotFoundException(string trackingNumber)
        : base($"No parcel found with tracking number '{trackingNumber}'.")
    {
        TrackingNumber = trackingNumber;
    }
}
