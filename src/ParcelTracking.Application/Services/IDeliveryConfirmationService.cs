using ParcelTracking.Application.DTOs.DeliveryConfirmations;

namespace ParcelTracking.Application.Services;

public interface IDeliveryConfirmationService
{
    Task<DeliveryConfirmationDto> CreateAsync(int parcelId, CreateDeliveryConfirmationRequest request);
    Task<DeliveryConfirmationDetailDto?> GetDetailByParcelIdAsync(int parcelId);
}
