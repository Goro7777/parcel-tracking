using ParcelTracking.Application.DTOs.Parcels;

namespace ParcelTracking.Application.Services;

public interface IDeliveryConfirmationService
{
    Task<DeliveryConfirmationDto> CreateAsync(int parcelId, CreateDeliveryConfirmationRequest request);
}
