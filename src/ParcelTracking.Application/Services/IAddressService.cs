using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Common;

namespace ParcelTracking.Application.Services;

public interface IAddressService
{
    Task<PagedResult<AddressDto>> GetAllAsync(int page = 1, int pageSize = 50);
    Task<AddressDto?> GetByIdAsync(int id);
    Task<AddressDto> CreateAsync(CreateAddressRequest request);
    Task<AddressDto?> UpdateAsync(int id, UpdateAddressRequest request);
    Task<bool> DeleteAsync(int id);
}
