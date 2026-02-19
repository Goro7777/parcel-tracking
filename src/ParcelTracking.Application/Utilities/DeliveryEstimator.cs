using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Utilities;

public static class DeliveryEstimator
{
    private static readonly Dictionary<ServiceType, int> TransitDays = new()
    {
        [ServiceType.Standard] = 7,
        [ServiceType.Express] = 3,
        [ServiceType.Overnight] = 1,
        [ServiceType.Economy] = 10
    };

    public static DateTime EstimateDeliveryDate(
        ServiceType serviceType,
        DateTime registrationDate)
    {
        var days = TransitDays.GetValueOrDefault(serviceType, 7);
        return AddBusinessDays(registrationDate, days);
    }

    private static DateTime AddBusinessDays(DateTime start, int days)
    {
        var current = start;
        var added = 0;

        while (added < days)
        {
            current = current.AddDays(1);
            if (current.DayOfWeek != DayOfWeek.Saturday &&
                current.DayOfWeek != DayOfWeek.Sunday)
            {
                added++;
            }
        }

        return current;
    }
}
