using ParcelTracking.Application.Results;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public interface IParcelStatusService
{
    Task<StatusTransitionResult> TransitionStatusAsync(int parcelId, ParcelStatus newStatus);
}
