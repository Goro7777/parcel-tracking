using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Application.DTOs.Addresses;

public static class AddressExtensions
{
    public static AddressDto ToDto(this Address address) => new()
    {
        Id = address.Id,
        Street1 = address.Street1,
        Street2 = address.Street2,
        City = address.City,
        State = address.State,
        PostalCode = address.PostalCode,
        CountryCode = address.CountryCode,
        IsResidential = address.IsResidential,
        ContactName = address.ContactName,
        CompanyName = address.CompanyName,
        Phone = address.Phone,
        Email = address.Email
    };
}
