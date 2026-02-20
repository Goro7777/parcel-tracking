using ParcelTracking.Application.DTOs.Parcels;

namespace ParcelTracking.Application.Services;

public interface IParcelService
{
    Task<ParcelDto> RegisterAsync(RegisterParcelRequest request);
    Task<ParcelDto?> GetByIdAsync(int id);
    Task<ParcelTrackingDto?> GetByTrackingNumberAsync(string trackingNumber);
}
