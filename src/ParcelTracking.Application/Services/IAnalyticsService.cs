using ParcelTracking.Application.DTOs.Analytics;

namespace ParcelTracking.Application.Services;

public interface IAnalyticsService
{
    Task<List<ParcelCountByStatusDto>> GetParcelCountByStatusAsync();
    Task<DeliveryPerformanceDto> GetDeliveryPerformanceAsync(DateTimeOffset? from, DateTimeOffset? to);
    Task<List<ExceptionReasonDto>> GetExceptionReasonsAsync(DateTimeOffset? from, DateTimeOffset? to);
    Task<List<ServiceBreakdownDto>> GetServiceBreakdownAsync(DateTimeOffset? from, DateTimeOffset? to);
}
