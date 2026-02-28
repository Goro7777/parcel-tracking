using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Analytics;

public class ParcelCountByStatusDto
{
    public ParcelStatus Status { get; set; }
    public int Count { get; set; }
}
