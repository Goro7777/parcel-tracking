using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Application.Services;

public interface ITimeZoneResolver
{
    string GetIanaTimeZone(Address address);
}
