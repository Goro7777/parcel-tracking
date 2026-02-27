using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Domain.Exceptions;

public class InvalidParcelStatusException : Exception
{
    public int ParcelId { get; }
    public ParcelStatus CurrentStatus { get; }

    public InvalidParcelStatusException(int parcelId, ParcelStatus currentStatus, string message)
        : base(message)
    {
        ParcelId = parcelId;
        CurrentStatus = currentStatus;
    }
}
