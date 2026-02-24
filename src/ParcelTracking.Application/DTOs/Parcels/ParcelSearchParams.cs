using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public class ParcelSearchParams
{
    public ParcelStatus? Status { get; set; }
    public ServiceType? ServiceType { get; set; }
    public DateTimeOffset? CreatedFrom { get; set; }
    public DateTimeOffset? CreatedTo { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? Keyword { get; set; }
    public string? SortBy { get; set; }
    public bool SortDescending { get; set; } = true;
    public int PageSize { get; set; } = 20;
    public string? Cursor { get; set; }
}
