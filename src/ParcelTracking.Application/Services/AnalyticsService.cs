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
        var fromDate = from ?? DateTimeOffset.UtcNow.AddDays(-30);
        var toDate = to ?? DateTimeOffset.UtcNow;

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

    public async Task<List<ExceptionReasonDto>> GetExceptionReasonsAsync(
        DateTimeOffset? from,
        DateTimeOffset? to)
    {
        var fromDate = from ?? DateTimeOffset.UtcNow.AddDays(-30);
        var toDate = to ?? DateTimeOffset.UtcNow;

        if (fromDate > toDate)
        {
            throw new ArgumentException("'from' date cannot be after 'to' date");
        }

        // Get exception tracking events with delay reasons
        var reasons = await _db.TrackingEvents
            .Where(e => e.EventType == EventType.Exception
                     && !string.IsNullOrEmpty(e.DelayReason)
                     && e.Timestamp >= fromDate
                     && e.Timestamp <= toDate)
            .GroupBy(e => e.DelayReason)
            .Select(g => new
            {
                Reason = g.Key!,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count)
            .ToListAsync();

        if (reasons.Count == 0)
        {
            return new List<ExceptionReasonDto>();
        }

        var totalExceptions = reasons.Sum(r => r.Count);

        return reasons.Select(r => new ExceptionReasonDto
        {
            Reason = r.Reason,
            Count = r.Count,
            Percentage = Math.Round((double)r.Count / totalExceptions * 100, 1)
        }).ToList();
    }

    public async Task<List<ServiceBreakdownDto>> GetServiceBreakdownAsync(
        DateTimeOffset? from,
        DateTimeOffset? to)
    {
        var fromDate = from ?? DateTimeOffset.UtcNow.AddDays(-30);
        var toDate = to ?? DateTimeOffset.UtcNow;

        if (fromDate > toDate)
        {
            throw new ArgumentException("'from' date cannot be after 'to' date");
        }

        var query = _db.Parcels
            .Where(p => p.CreatedAt >= fromDate && p.CreatedAt <= toDate);

        // Group by service type and get counts
        var serviceGroups = await query
            .GroupBy(p => p.ServiceType)
            .Select(g => new
            {
                ServiceType = g.Key,
                Count = g.Count(),
                DeliveredParcels = g.Where(p => p.Status == ParcelStatus.Delivered
                                              && p.ActualDeliveryDate != null)
                                    .Select(p => new
                                    {
                                        p.CreatedAt,
                                        p.ActualDeliveryDate
                                    })
                                    .ToList()
            })
            .ToListAsync();

        return serviceGroups.Select(g => new ServiceBreakdownDto
        {
            ServiceType = g.ServiceType.ToString(),
            Count = g.Count,
            AverageDeliveryTimeHours = g.DeliveredParcels.Any()
                ? Math.Round(g.DeliveredParcels
                    .Average(p => (p.ActualDeliveryDate!.Value - p.CreatedAt).TotalHours), 1)
                : 0
        }).ToList();
    }
}
