using System.ComponentModel.DataAnnotations;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.TrackingEvents;

public class CreateTrackingEventRequest
{
    [Required]
    public DateTimeOffset Timestamp { get; set; }

    [Required]
    public EventType EventType { get; set; }

    [Required]
    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? LocationCity { get; set; }

    [MaxLength(100)]
    public string? LocationState { get; set; }

    [MaxLength(100)]
    public string? LocationCountry { get; set; }

    [MaxLength(500)]
    public string? DelayReason { get; set; }
}
