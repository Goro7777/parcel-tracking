using ParcelTracking.Application.DTOs.Parcels;

namespace ParcelTracking.Application.Services;

public interface IParcelService
{
    Task<ParcelResponse> RegisterAsync(RegisterParcelRequest request);
}
