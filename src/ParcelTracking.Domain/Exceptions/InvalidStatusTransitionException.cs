using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Domain.Exceptions;

public class InvalidStatusTransitionException : Exception
{
    public ParcelStatus CurrentStatus { get; }
    public ParcelStatus RequestedStatus { get; }
    public ParcelStatus[] AllowedStatuses { get; }

    public InvalidStatusTransitionException(
        ParcelStatus current,
        ParcelStatus requested,
        ParcelStatus[] allowed)
        : base($"Cannot transition from '{current}' to '{requested}'")
    {
        CurrentStatus = current;
        RequestedStatus = requested;
        AllowedStatuses = allowed;
    }
}
