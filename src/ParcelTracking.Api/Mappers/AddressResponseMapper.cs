using ParcelTracking.Api.Responses.Addresses;
using ParcelTracking.Application.DTOs.Addresses;

namespace ParcelTracking.Api.Mappers;

public static class AddressResponseMapper
{
    public static AddressResponse ToResponse(this AddressDto dto) => new()
    {
        Id = dto.Id,
        Street1 = dto.Street1,
        Street2 = dto.Street2,
        City = dto.City,
        State = dto.State,
        PostalCode = dto.PostalCode,
        CountryCode = dto.CountryCode,
        ContactName = dto.ContactName,
        Phone = dto.Phone
    };
}
