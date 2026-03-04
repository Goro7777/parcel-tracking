using ParcelTracking.Application.DTOs.DeliveryEstimation;
using ParcelTracking.Application.Enums;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class DeliveryEstimationService : IDeliveryEstimationService
{
    private readonly ITimeZoneResolver _timeZoneResolver;

    public DeliveryEstimationService(ITimeZoneResolver timeZoneResolver)
    {
        _timeZoneResolver = timeZoneResolver;
    }

    private record TransitTimeRange(int MinDays, int MaxDays);

    private static readonly Dictionary<ServiceType, TransitTimeRange> DomesticTransitTimes = new()
    {
        [ServiceType.Economy] = new TransitTimeRange(5, 7),
        [ServiceType.Standard] = new TransitTimeRange(3, 5),
        [ServiceType.Express] = new TransitTimeRange(1, 2),
        [ServiceType.Overnight] = new TransitTimeRange(1, 1)
    };

    private const int InternationalMinAdditionalDays = 3;
    private const int InternationalMaxAdditionalDays = 5;

    public DeliveryEstimateResult Calculate(Parcel parcel)
    {
        var isInternational = IsInternational(parcel);
        var transitRange = GetTransitTimeRange(parcel.ServiceType, isInternational);
        var startDate = DateOnly.FromDateTime(parcel.CreatedAt.DateTime);

        var earliest = AddBusinessDays(startDate, transitRange.MinDays);
        var latest = AddBusinessDays(startDate, transitRange.MaxDays);
        var confidence = DetermineConfidence(parcel.Status);

        var result = new DeliveryEstimateResult
        {
            EarliestDelivery = earliest,
            LatestDelivery = latest,
            Confidence = confidence,
            IsTimeSensitive = parcel.IsTimeSensitive
        };

        // Enrich with timezone-aware times when time-sensitive
        if (parcel.IsTimeSensitive && parcel.DeliveryTimePromise.HasValue)
        {
            var tzId = _timeZoneResolver.GetIanaTimeZone(parcel.RecipientAddress);
            var tz = TryGetTimeZoneInfo(tzId);

            result = result with
            {
                EarliestDeliveryTime = ToLocalOffset(earliest, parcel.DeliveryTimePromise.Value, tz),
                LatestDeliveryTime = ToLocalOffset(latest, parcel.DeliveryTimePromise.Value, tz),
                DeliveryTimeZoneId = tzId
            };
        }

        return result;
    }

    public DeliveryEstimateResult Recalculate(Parcel parcel, DateOnly fromDate)
    {
        var isInternational = IsInternational(parcel);
        var transitRange = GetTransitTimeRange(parcel.ServiceType, isInternational);

        var elapsed = CountBusinessDays(
            DateOnly.FromDateTime(parcel.CreatedAt.DateTime), fromDate);
        var remainingMin = Math.Max(1, transitRange.MinDays - elapsed);
        var remainingMax = Math.Max(1, transitRange.MaxDays - elapsed);

        var earliest = AddBusinessDays(fromDate, remainingMin);
        var latest = AddBusinessDays(fromDate, remainingMax);
        var confidence = DetermineConfidence(parcel.Status);

        var result = new DeliveryEstimateResult
        {
            EarliestDelivery = earliest,
            LatestDelivery = latest,
            Confidence = confidence,
            IsTimeSensitive = parcel.IsTimeSensitive
        };

        // Enrich with timezone-aware times when time-sensitive
        if (parcel.IsTimeSensitive && parcel.DeliveryTimePromise.HasValue)
        {
            var tzId = _timeZoneResolver.GetIanaTimeZone(parcel.RecipientAddress);
            var tz = TryGetTimeZoneInfo(tzId);

            result = result with
            {
                EarliestDeliveryTime = ToLocalOffset(earliest, parcel.DeliveryTimePromise.Value, tz),
                LatestDeliveryTime = ToLocalOffset(latest, parcel.DeliveryTimePromise.Value, tz),
                DeliveryTimeZoneId = tzId
            };
        }

        return result;
    }

    private static bool IsInternational(Parcel parcel) =>
        !string.Equals(
            parcel.ShipperAddress.CountryCode,
            parcel.RecipientAddress.CountryCode,
            StringComparison.OrdinalIgnoreCase);

    private static TransitTimeRange GetTransitTimeRange(
        ServiceType serviceType, bool isInternational)
    {
        var baseRange = DomesticTransitTimes[serviceType];
        return isInternational
            ? new TransitTimeRange(
                baseRange.MinDays + InternationalMinAdditionalDays,
                baseRange.MaxDays + InternationalMaxAdditionalDays)
            : baseRange;
    }

    private static DeliveryConfidenceLevel DetermineConfidence(ParcelStatus status) =>
        status switch
        {
            ParcelStatus.OutForDelivery => DeliveryConfidenceLevel.High,
            ParcelStatus.Delivered => DeliveryConfidenceLevel.High,
            ParcelStatus.InTransit => DeliveryConfidenceLevel.Medium,
            _ => DeliveryConfidenceLevel.Low
        };

    private static DateOnly AddBusinessDays(DateOnly startDate, int businessDays)
    {
        var current = startDate;
        var added = 0;
        while (added < businessDays)
        {
            current = current.AddDays(1);
            if (current.DayOfWeek is not DayOfWeek.Saturday
                and not DayOfWeek.Sunday)
                added++;
        }
        return current;
    }

    private static int CountBusinessDays(DateOnly from, DateOnly to)
    {
        var count = 0;
        var current = from;
        while (current < to)
        {
            current = current.AddDays(1);
            if (current.DayOfWeek is not DayOfWeek.Saturday
                and not DayOfWeek.Sunday)
                count++;
        }
        return count;
    }

    /// <summary>
    /// Combines a date + local time promise + timezone into a DateTimeOffset.
    /// Handles DST correctly by resolving the offset for that specific date.
    /// </summary>
    private static DateTimeOffset ToLocalOffset(DateOnly date, TimeOnly time, TimeZoneInfo tz)
    {
        var year = date.Year;
        var month = date.Month;
        var day = date.Day;
        var hour = time.Hour;
        var minute = time.Minute;
        var second = time.Second;

        var local = new DateTime(year, month, day, hour, minute, second);
        var offset = tz.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }

    /// <summary>
    /// Attempts to get TimeZoneInfo, with fallback for Windows/Linux IANA ID compatibility.
    /// On Windows, converts IANA IDs to Windows IDs first.
    /// </summary>
    private static TimeZoneInfo TryGetTimeZoneInfo(string ianaTimeZoneId)
    {
        try
        {
            // Try IANA ID first (works on Linux/macOS)
            return TimeZoneInfo.FindSystemTimeZoneById(ianaTimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            // If IANA fails, try Windows timezone ID (for Windows compatibility)
            var windowsId = ConvertIanaToWindows(ianaTimeZoneId);
            if (windowsId != null)
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(windowsId);
                }
                catch
                {
                    // Fall through to UTC
                }
            }

            return TimeZoneInfo.Utc;
        }
        catch (Exception)
        {
            return TimeZoneInfo.Utc;
        }
    }

    /// <summary>
    /// Converts IANA timezone IDs to Windows timezone IDs for Windows compatibility.
    /// Returns null if no mapping exists.
    /// </summary>
    private static string? ConvertIanaToWindows(string ianaTimeZoneId)
    {
        return ianaTimeZoneId switch
        {
            "America/New_York" => "Eastern Standard Time",
            "America/Chicago" => "Central Standard Time",
            "America/Denver" => "Mountain Standard Time",
            "America/Los_Angeles" => "Pacific Standard Time",
            "America/Toronto" => "Eastern Standard Time",
            "America/Mexico_City" => "Central Standard Time (Mexico)",
            "Europe/London" => "GMT Standard Time",
            "Europe/Paris" => "Romance Standard Time",
            "Europe/Berlin" => "W. Europe Standard Time",
            "Asia/Tokyo" => "Tokyo Standard Time",
            "Asia/Shanghai" => "China Standard Time",
            "Asia/Kolkata" => "India Standard Time",
            "Australia/Sydney" => "AUS Eastern Standard Time",
            "Etc/UTC" => "UTC",
            _ => null
        };
    }
}
