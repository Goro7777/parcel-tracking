using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class StatusTransitionResult
{
    public bool IsSuccess { get; private init; }
    public string? ErrorType { get; private init; }
    public string? ErrorMessage { get; private init; }
    public ParcelStatus? CurrentStatus { get; private init; }
    public ParcelStatus? RequestedStatus { get; private init; }
    public IReadOnlySet<ParcelStatus>? AllowedStatuses { get; private init; }
    public ParcelDto? ParcelDto { get; private init; }

    public static StatusTransitionResult Success(ParcelDto parcelDto) => new()
    {
        IsSuccess = true,
        ParcelDto = parcelDto
    };

    public static StatusTransitionResult NotFound(int parcelId) => new()
    {
        IsSuccess = false,
        ErrorType = "not_found",
        ErrorMessage = $"Parcel with ID {parcelId} was not found"
    };

    public static StatusTransitionResult TerminalState(ParcelStatus current) => new()
    {
        IsSuccess = false,
        ErrorType = "terminal_state",
        ErrorMessage = $"Parcel is in terminal state '{current}' and cannot be modified",
        CurrentStatus = current
    };

    public static StatusTransitionResult InvalidTransition(
        ParcelStatus current,
        ParcelStatus requested,
        IReadOnlySet<ParcelStatus> allowed) => new()
    {
        IsSuccess = false,
        ErrorType = "invalid_transition",
        ErrorMessage = $"Cannot transition from '{current}' to '{requested}'",
        CurrentStatus = current,
        RequestedStatus = requested,
        AllowedStatuses = allowed
    };
}
