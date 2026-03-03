using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Exceptions;

namespace ParcelTracking.Application.Services;

public class AddressService : IAddressService
{
    private readonly IParcelTrackingDbContext _db;
    private readonly ILogger<AddressService> _logger;

    public AddressService(
        IParcelTrackingDbContext db,
        ILogger<AddressService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PagedResult<AddressDto>> GetAllAsync(int page = 1, int pageSize = 50)
    {
        var totalCount = await _db.Addresses.CountAsync();

        var addresses = await _db.Addresses
            .OrderBy(a => a.City)
            .ThenBy(a => a.Street1)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<AddressDto>
        {
            Items = addresses.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<AddressDto> GetByIdAsync(int id)
    {
        var address = await _db.Addresses.FindAsync(id);

        if (address is null)
            throw new AddressNotFoundException(id);

        return MapToDto(address);
    }

    public async Task<AddressDto> CreateAsync(CreateAddressRequest request)
    {
        var address = new Address
        {
            Street1 = request.Street1,
            Street2 = request.Street2,
            City = request.City,
            State = request.State,
            PostalCode = request.PostalCode,
            CountryCode = request.CountryCode,
            IsResidential = request.IsResidential,
            ContactName = request.ContactName,
            CompanyName = request.CompanyName,
            Phone = request.Phone,
            Email = request.Email
        };

        _db.Addresses.Add(address);
        await _db.SaveChangesAsync();

        _logger.LogInformation(
            "Created address {AddressId} for {ContactName} in {City}",
            address.Id, address.ContactName, address.City);

        return MapToDto(address);
    }

    public async Task<AddressDto> UpdateAsync(int id, UpdateAddressRequest request)
    {
        var address = await _db.Addresses.FindAsync(id);

        if (address is null)
            throw new AddressNotFoundException(id);

        address.Street1 = request.Street1;
        address.Street2 = request.Street2;
        address.City = request.City;
        address.State = request.State;
        address.PostalCode = request.PostalCode;
        address.CountryCode = request.CountryCode;
        address.IsResidential = request.IsResidential;
        address.ContactName = request.ContactName;
        address.CompanyName = request.CompanyName;
        address.Phone = request.Phone;
        address.Email = request.Email;

        await _db.SaveChangesAsync();

        _logger.LogInformation("Updated address {AddressId}", address.Id);

        return MapToDto(address);
    }

    public async Task DeleteAsync(int id)
    {
        var address = await _db.Addresses.FindAsync(id);

        if (address is null)
            throw new AddressNotFoundException(id);

        // Check referential integrity
        var parcelCount = await _db.Parcels
            .CountAsync(p => p.ShipperAddressId == id || p.RecipientAddressId == id);

        if (parcelCount > 0)
        {
            throw new InvalidOperationException(
                $"Cannot delete address. It is referenced by {parcelCount} parcel(s).");
        }

        _db.Addresses.Remove(address);
        await _db.SaveChangesAsync();

        _logger.LogInformation("Deleted address {AddressId}", id);
    }

    private static AddressDto MapToDto(Address address) => new()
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
