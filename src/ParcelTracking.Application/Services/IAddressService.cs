using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Common;

namespace ParcelTracking.Application.Services;

public interface IAddressService
{
    Task<PagedResult<AddressResponse>> GetAllAsync(int page = 1, int pageSize = 50);
    Task<AddressResponse?> GetByIdAsync(int id);
    Task<AddressResponse> CreateAsync(CreateAddressRequest request);
    Task<AddressResponse?> UpdateAsync(int id, UpdateAddressRequest request);
    Task<bool> DeleteAsync(int id);
}
