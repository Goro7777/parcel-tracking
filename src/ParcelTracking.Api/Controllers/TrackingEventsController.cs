using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Asp.Versioning;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Application.Services;

namespace ParcelTracking.Api.Controllers;

/// <summary>
/// Manages tracking events for parcels (scan events, location updates, status changes).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/parcels/{parcelId}/events")]
[Tags("Tracking Events")]
public class TrackingEventsController : ControllerBase
{
    private readonly ITrackingEventService _trackingEventService;

    public TrackingEventsController(ITrackingEventService trackingEventService)
    {
        _trackingEventService = trackingEventService;
    }

    /// <summary>
    /// Creates a new tracking event for a parcel.
    /// </summary>
    /// <param name="parcelId">The parcel ID.</param>
    /// <param name="request">The tracking event details (type, location, timestamp, description).</param>
    /// <returns>The created tracking event.</returns>
    /// <response code="201">Tracking event created successfully.</response>
    /// <response code="400">Invalid event timestamp (cannot be in the future or before parcel creation).</response>
    /// <response code="404">Parcel not found.</response>
    [HttpPost]
    [ProducesResponseType(typeof(TrackingEventDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TrackingEventDto>> Create(
        int parcelId,
        CreateTrackingEventRequest request)
    {
        try
        {
            var result = await _trackingEventService.CreateAsync(parcelId, request);
            return CreatedAtAction(nameof(GetEventHistory), new { parcelId }, result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Parcel not found",
                Detail = ex.Message,
                Status = 404
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid event timestamp",
                Detail = ex.Message,
                Status = 400
            });
        }
    }

    /// <summary>
    /// Retrieves the tracking event history for a parcel, optionally filtered by date range.
    /// </summary>
    /// <param name="parcelId">The parcel ID.</param>
    /// <param name="from">Optional start date for filtering events.</param>
    /// <param name="to">Optional end date for filtering events.</param>
    /// <returns>List of tracking events ordered by timestamp.</returns>
    /// <response code="200">Returns the tracking event history.</response>
    /// <response code="400">Invalid date range (from date after to date).</response>
    /// <response code="404">Parcel not found.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<TrackingEventDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<TrackingEventDto>>> GetEventHistory(
        int parcelId,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null)
    {
        try
        {
            var events = await _trackingEventService.GetByParcelIdAsync(parcelId, from, to);
            return Ok(events);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Parcel not found",
                Detail = ex.Message,
                Status = 404
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid date range",
                Detail = ex.Message,
                Status = 400
            });
        }
    }
}
