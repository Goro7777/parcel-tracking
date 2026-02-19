namespace ParcelTracking.Application.Utilities;

public static class DeliveryEstimator
{
    private static readonly Dictionary<string, int> TransitDays = new()
    {
        ["Standard"] = 7,
        ["Express"] = 3,
        ["Overnight"] = 1,
        ["Economy"] = 10
    };

    public static DateTime EstimateDeliveryDate(
        string serviceType,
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
