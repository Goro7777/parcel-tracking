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
    /// <returns>List of status counts for pipeline monitoring.</returns>
    /// <response code="200">Returns the parcel counts grouped by status.</response>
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
    /// <param name="from">Start date (defaults to 30 days ago).</param>
    /// <param name="to">End date (defaults to now).</param>
    /// <returns>Aggregated delivery metrics including on-time percentage and average delivery time.</returns>
    /// <response code="200">Returns delivery performance statistics.</response>
    /// <response code="400">Invalid date range (from date after to date).</response>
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
