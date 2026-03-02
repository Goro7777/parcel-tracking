using ParcelTracking.Domain.Enums;
using ParcelTracking.Application.Validation;

namespace ParcelTracking.Application.DTOs.Parcels;

/// <summary>
/// Search and filter parameters for parcel queries with cursor-based pagination.
/// </summary>
[DateRangeValid]
public class ParcelSearchParams
{
    /// <summary>
    /// Filter by parcel status (optional).
    /// </summary>
    /// <example>InTransit</example>
    public ParcelStatus? Status { get; set; }

    /// <summary>
    /// Filter by service type (optional).
    /// </summary>
    /// <example>Express</example>
    public ServiceType? ServiceType { get; set; }

    /// <summary>
    /// Filter parcels created on or after this date (optional).
    /// </summary>
    /// <example>2026-01-01T00:00:00Z</example>
    public DateTimeOffset? CreatedFrom { get; set; }

    /// <summary>
    /// Filter parcels created on or before this date (optional).
    /// </summary>
    /// <example>2026-01-31T23:59:59Z</example>
    public DateTimeOffset? CreatedTo { get; set; }

    /// <summary>
    /// Filter by shipper or recipient city (optional).
    /// </summary>
    /// <example>Seattle</example>
    public string? City { get; set; }

    /// <summary>
    /// Filter by shipper or recipient country code (optional).
    /// </summary>
    /// <example>US</example>
    public string? Country { get; set; }

    /// <summary>
    /// Search by tracking number or description (optional, case-insensitive).
    /// </summary>
    /// <example>PKT</example>
    public string? Keyword { get; set; }

    /// <summary>
    /// Sort field: "CreatedAt" (default), "EstimatedDeliveryDate", or "Status".
    /// </summary>
    /// <example>CreatedAt</example>
    public string? SortBy { get; set; }

    /// <summary>
    /// Sort direction: true for descending (newest first), false for ascending.
    /// </summary>
    /// <example>true</example>
    public bool SortDescending { get; set; } = true;

    /// <summary>
    /// Number of results per page (1-100, default 20).
    /// </summary>
    /// <example>20</example>
    public int PageSize { get; set; } = 20;

    /// <summary>
    /// Opaque cursor for pagination. Use the NextCursor from a previous response to fetch the next page.
    /// </summary>
    /// <example>Y3JlYXRlZGF0OjIwMjYtMDMtMDE6MTI=</example>
    public string? Cursor { get; set; }
}
