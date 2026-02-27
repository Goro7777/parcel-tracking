using Microsoft.AspNetCore.JsonPatch;
using ParcelTracking.Application.DTOs.DeliveryEstimation;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public interface IParcelService
{
    Task<ParcelDto> RegisterAsync(RegisterParcelRequest request);
    Task<ParcelDto> GetByIdAsync(int id);
    Task<ParcelTrackingDto> GetByTrackingNumberAsync(string trackingNumber);
    Task<ParcelDto> UpdateAsync(int id, JsonPatchDocument<ParcelPatchModel> patchDoc);
    Task<PagedResult<ParcelDto>> SearchParcelsAsync(ParcelSearchParams searchParams);
    Task<ParcelDto> ReportExceptionAsync(int parcelId, ExceptionReason reason);
    Task<ParcelDto> RetryDeliveryAsync(int parcelId, RetryDeliveryRequest request);
    Task<List<ParcelDto>> GetExceptionParcelsAsync();
    Task<EstimatedDeliveryDto> CalculateEstimatedDeliveryAsync(int parcelId);
    Task<EstimatedDeliveryDto> RecalculateEstimatedDeliveryAsync(int parcelId);
}
