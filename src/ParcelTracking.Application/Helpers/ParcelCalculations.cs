using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Helpers;

public static class ParcelCalculations
{
    public static int CalculateDaysInTransit(DateTimeOffset createdAt, DateTimeOffset? deliveredAt)
    {
        var endDate = deliveredAt ?? DateTimeOffset.UtcNow;
        return (int)(endDate - createdAt).TotalDays;
    }

    public static bool IsDelivered(ParcelStatus status)
    {
        return status == ParcelStatus.Delivered;
    }
}
