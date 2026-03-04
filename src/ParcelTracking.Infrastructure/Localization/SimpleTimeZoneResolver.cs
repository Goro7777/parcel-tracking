using ParcelTracking.Application.Services;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Infrastructure.Localization;

public class SimpleTimeZoneResolver : ITimeZoneResolver
{
    // US: state-level resolution (handles split-timezone states simply)
    private static readonly Dictionary<string, string> UsStateTimeZones = new()
    {
        ["IL"] = "America/Chicago",
        ["NY"] = "America/New_York",
        ["CA"] = "America/Los_Angeles",
        ["TX"] = "America/Chicago",
        ["CO"] = "America/Denver",
        ["WA"] = "America/Los_Angeles",
        ["FL"] = "America/New_York",
    };

    // Country-level defaults (capital / most populous timezone)
    private static readonly Dictionary<string, string> CountryTimeZones = new()
    {
        ["US"] = "America/New_York",
        ["GB"] = "Europe/London",
        ["DE"] = "Europe/Berlin",
        ["FR"] = "Europe/Paris",
        ["JP"] = "Asia/Tokyo",
        ["CN"] = "Asia/Shanghai",
        ["AU"] = "Australia/Sydney",
        ["CA"] = "America/Toronto",
        ["MX"] = "America/Mexico_City",
        ["IN"] = "Asia/Kolkata",
    };

    public string GetIanaTimeZone(Address address)
    {
        // US addresses: try state-level first
        if (string.Equals(address.CountryCode, "US", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(address.State)
            && UsStateTimeZones.TryGetValue(address.State.ToUpperInvariant(), out var stateZone))
        {
            return stateZone;
        }

        // All countries: fall back to country default
        if (!string.IsNullOrEmpty(address.CountryCode)
            && CountryTimeZones.TryGetValue(address.CountryCode.ToUpperInvariant(), out var countryZone))
        {
            return countryZone;
        }

        return "Etc/UTC"; // safe fallback
    }
}
