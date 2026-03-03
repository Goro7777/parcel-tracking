using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Asp.Versioning;
using ParcelTracking.Application.DTOs.Analytics;
using ParcelTracking.Application.Services;

namespace ParcelTracking.Api.Controllers;

/// <summary>
/// Provides analytics and operational insights for parcel tracking.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Analytics")]
[Authorize]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _analytics;

    public AnalyticsController(IAnalyticsService analytics)
    {
        _analytics = analytics;
    }

    /// <summary>
    /// Returns the current count of parcels in each status.
    /// </summary>
    /// <returns>List of status counts for pipeline monitoring and operations dashboard.</returns>
    /// <response code="200">Returns the parcel counts grouped by status - all 7 statuses included even if zero.</response>
    /// <remarks>
    /// Returns real-time counts for all parcel statuses: LabelCreated, PickedUp, InTransit,
    /// OutForDelivery, Delivered, Exception, and Returned. Even statuses with zero parcels
    /// are included for consistent response structure. Response is cached for 60 seconds.
    /// Use this endpoint for operations dashboards to monitor pipeline health.
    /// </remarks>
    [HttpGet("parcel-count-by-status")]
    [ResponseCache(CacheProfileName = "RealTime")]
    [ProducesResponseType(typeof(List<ParcelCountByStatusDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ParcelCountByStatusDto>>> GetParcelCountByStatus()
    {
        var counts = await _analytics.GetParcelCountByStatusAsync();
        return Ok(counts);
    }

    /// <summary>
    /// Returns delivery performance statistics for a given date range.
    /// </summary>
    /// <param name="from">Start date for the analysis period (defaults to 30 days ago if not provided).</param>
    /// <param name="to">End date for the analysis period (defaults to current time if not provided).</param>
    /// <returns>Aggregated delivery metrics including total parcels, status breakdown, on-time percentage, and average delivery time.</returns>
    /// <response code="200">Returns comprehensive delivery performance statistics for the specified date range.</response>
    /// <response code="400">Invalid date range - 'from' date is after 'to' date.</response>
    /// <remarks>
    /// Calculates key performance indicators for parcel delivery operations within a date range.
    /// Metrics include: total parcel count, delivered count, in-transit count (includes PickedUp,
    /// InTransit, and OutForDelivery statuses), exception count, average delivery time in hours,
    /// and on-time delivery percentage. If no date range is specified, defaults to the last 30 days.
    /// Response is cached for 5 minutes and varies by query parameters (each date range gets its own
    /// cache entry). Use this for management reports and operational performance monitoring.
    /// </remarks>
    [HttpGet("delivery-performance")]
    [ResponseCache(CacheProfileName = "Analytics", VaryByQueryKeys = new[] { "from", "to" })]
    [ProducesResponseType(typeof(DeliveryPerformanceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DeliveryPerformanceDto>> GetDeliveryPerformance(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to)
    {
        try
        {
            var performance = await _analytics.GetDeliveryPerformanceAsync(from, to);
            return Ok(performance);
        }
        catch (ArgumentException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Date Range",
                statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
