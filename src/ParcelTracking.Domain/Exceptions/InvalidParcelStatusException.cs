using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Domain.Exceptions;

public class InvalidParcelStatusException : Exception
{
    public int ParcelId { get; }
    public ParcelStatus CurrentStatus { get; }

    public InvalidParcelStatusException(int parcelId, ParcelStatus currentStatus, string operation)
        : base($"Cannot {operation} for parcel {parcelId} in {currentStatus} status")
    {
        ParcelId = parcelId;
        CurrentStatus = currentStatus;
    }
}
