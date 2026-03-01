namespace ParcelTracking.Application.DTOs.Parcels;

/// <summary>
/// Request to retry delivery for a parcel in exception status.
/// </summary>
public class RetryDeliveryRequest
{
    /// <summary>
    /// New estimated delivery date for the retry attempt. Must be in the future.
    /// </summary>
    /// <example>2026-03-05T00:00:00Z</example>
    public DateTimeOffset NewEstimatedDeliveryDate { get; set; }
}
