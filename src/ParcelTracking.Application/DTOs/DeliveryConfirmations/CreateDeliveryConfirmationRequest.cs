using ParcelTracking.Application.Validation;

namespace ParcelTracking.Application.DTOs.DeliveryConfirmations;

/// <summary>
/// Request to create a delivery confirmation for a delivered parcel.
/// </summary>
public class CreateDeliveryConfirmationRequest
{
    /// <summary>
    /// Name of the person who received the parcel.
    /// </summary>
    /// <example>John Smith</example>
    [RequiredNonWhitespace]
    public required string ReceivedBy { get; init; }

    /// <summary>
    /// Specific location where the parcel was delivered (e.g., "Front door", "Mailroom").
    /// </summary>
    /// <example>Front porch</example>
    [RequiredNonWhitespace]
    public required string DeliveryLocation { get; init; }

    /// <summary>
    /// Base64-encoded signature image (optional). Must be valid base64 if provided.
    /// </summary>
    /// <example>iVBORw0KGgoAAAANSUhEUgAAAAUA...</example>
    [ValidBase64]
    public string? SignatureImage { get; init; }

    /// <summary>
    /// Timestamp when the parcel was delivered. Cannot be in the future.
    /// </summary>
    /// <example>2026-03-01T14:30:00Z</example>
    [DeliveredAtInPast]
    public required DateTimeOffset DeliveredAt { get; init; }
}

