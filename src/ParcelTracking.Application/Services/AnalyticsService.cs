using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.Analytics;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.Services;

public class AnalyticsService : IAnalyticsService
{
    private readonly IParcelTrackingDbContext _db;

    public AnalyticsService(IParcelTrackingDbContext db)
    {
        _db = db;
    }

    public async Task<List<ParcelCountByStatusDto>> GetParcelCountByStatusAsync()
    {
        var counts = await _db.Parcels
            .GroupBy(p => p.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count()
            })
            .ToListAsync();

        // Include all statuses, even with zero counts
        var allStatuses = Enum.GetValues<ParcelStatus>();

        return allStatuses.Select(status => new ParcelCountByStatusDto
        {
            Status = status,
            Count = counts.FirstOrDefault(c => c.Status == status)?.Count ?? 0
        }).ToList();
    }

    public async Task<DeliveryPerformanceDto> GetDeliveryPerformanceAsync(
        DateTimeOffset? from, 
        DateTimeOffset? to)
    {
        // Apply defaults
        var fromDate = from ?? DateTimeOffset.UtcNow.AddDays(-30);
        var toDate = to ?? DateTimeOffset.UtcNow;

        // Validate date range
        if (fromDate > toDate)
        {
            throw new ArgumentException("'from' date cannot be after 'to' date");
        }

        var query = _db.Parcels
            .Where(p => p.CreatedAt >= fromDate && p.CreatedAt <= toDate);

        var totalParcels = await query.CountAsync();

        if (totalParcels == 0)
        {
            return new DeliveryPerformanceDto
            {
                From = fromDate,
                To = toDate,
                TotalParcels = 0,
                Delivered = 0,
                InTransit = 0,
                Exceptions = 0,
                AverageDeliveryTimeHours = 0,
                OnTimePercentage = 0
            };
        }

        // Get status counts using GroupBy (single query approach)
        var statusCounts = await query
            .GroupBy(p => p.Status)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count()
            })
            .ToListAsync();

        var delivered = statusCounts
            .FirstOrDefault(s => s.Status == ParcelStatus.Delivered)?.Count ?? 0;

        var inTransit = statusCounts
            .Where(s => s.Status == ParcelStatus.InTransit
                      || s.Status == ParcelStatus.OutForDelivery
                      || s.Status == ParcelStatus.PickedUp)
            .Sum(s => s.Count);

        var exceptions = statusCounts
            .FirstOrDefault(s => s.Status == ParcelStatus.Exception)?.Count ?? 0;

        // Calculate average delivery time
        double averageDeliveryTimeHours = 0;

        var deliveredParcels = query
            .Where(p => p.Status == ParcelStatus.Delivered
                     && p.ActualDeliveryDate != null);

        if (await deliveredParcels.AnyAsync())
        {
            // Calculate hours difference in-memory since EF Core doesn't have DateDiffHour for all providers
            var deliveryTimes = await deliveredParcels
                .Select(p => new
                {
                    p.CreatedAt,
                    p.ActualDeliveryDate
                })
                .ToListAsync();

            averageDeliveryTimeHours = deliveryTimes
                .Average(p => (p.ActualDeliveryDate!.Value - p.CreatedAt).TotalHours);
        }

        // Calculate on-time percentage
        double onTimePercentage = 0;

        if (delivered > 0)
        {
            var onTimeCount = await query
                .CountAsync(p => p.Status == ParcelStatus.Delivered
                              && p.ActualDeliveryDate != null
                              && p.EstimatedDeliveryDate != null
                              && p.ActualDeliveryDate <= p.EstimatedDeliveryDate);

            onTimePercentage = Math.Round((double)onTimeCount / delivered * 100, 1);
        }

        return new DeliveryPerformanceDto
        {
            From = fromDate,
            To = toDate,
            TotalParcels = totalParcels,
            Delivered = delivered,
            InTransit = inTransit,
            Exceptions = exceptions,
            AverageDeliveryTimeHours = Math.Round(averageDeliveryTimeHours, 1),
            OnTimePercentage = onTimePercentage
        };
    }
}
