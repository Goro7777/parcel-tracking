using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

/// <summary>
/// Request to report a delivery exception for a parcel.
/// </summary>
public class ReportExceptionRequest
{
    /// <summary>
    /// Reason for the delivery exception (e.g., RecipientUnavailable, AddressNotFound, WeatherDelay).
    /// </summary>
    /// <example>RecipientUnavailable</example>
    public ExceptionReason Reason { get; set; }
}
