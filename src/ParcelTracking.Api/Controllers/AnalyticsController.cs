using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Analytics;
using ParcelTracking.Application.Services;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _analytics;

    public AnalyticsController(IAnalyticsService analytics)
    {
        _analytics = analytics;
    }

    [HttpGet("parcel-count-by-status")]
    [ResponseCache(CacheProfileName = "RealTime")]
    [ProducesResponseType(typeof(List<ParcelCountByStatusDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ParcelCountByStatusDto>>> GetParcelCountByStatus()
    {
        var counts = await _analytics.GetParcelCountByStatusAsync();
        return Ok(counts);
    }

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
