using System.ComponentModel.DataAnnotations;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.TrackingEvents;

/// <summary>
/// Request to create a new tracking event for a parcel.
/// </summary>
public class CreateTrackingEventRequest
{
    /// <summary>
    /// Timestamp when the event occurred. Must not be in the future or before parcel creation.
    /// </summary>
    /// <example>2026-03-01T10:30:00Z</example>
    [Required]
    public DateTimeOffset Timestamp { get; set; }

    /// <summary>
    /// Type of tracking event (LabelCreated, PickedUp, InTransit, OutForDelivery, Delivered, Exception, Returned).
    /// </summary>
    /// <example>InTransit</example>
    [Required]
    public EventType EventType { get; set; }

    /// <summary>
    /// Detailed description of the event (e.g., "Package arrived at distribution center").
    /// </summary>
    /// <example>Departed from origin facility</example>
    [Required]
    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// City where the event occurred (optional).
    /// </summary>
    /// <example>Chicago</example>
    [MaxLength(100)]
    public string? LocationCity { get; set; }

    /// <summary>
    /// State or province where the event occurred (optional).
    /// </summary>
    /// <example>IL</example>
    [MaxLength(100)]
    public string? LocationState { get; set; }

    /// <summary>
    /// Country where the event occurred (optional).
    /// </summary>
    /// <example>US</example>
    [MaxLength(100)]
    public string? LocationCountry { get; set; }

    /// <summary>
    /// Reason for delay if the event indicates an exception or delay (optional).
    /// </summary>
    /// <example>Weather delay</example>
    [MaxLength(500)]
    public string? DelayReason { get; set; }
}
