using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Asp.Versioning;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Application.Services;
using ParcelTracking.Domain.Exceptions;

namespace ParcelTracking.Api.Controllers;

/// <summary>
/// Manages tracking events for parcels (scan events, location updates, status changes).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/parcels/{parcelId}/events")]
[Tags("Tracking Events")]
[Authorize]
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
    /// <returns>The created tracking event with all location and timestamp details.</returns>
    /// <response code="201">Tracking event created successfully and added to parcel history.</response>
    /// <response code="400">Invalid event timestamp - cannot be in the future or before parcel creation date.</response>
    /// <response code="404">Parcel with the specified ID was not found in the system.</response>
    /// <response code="422">Invalid status transition - the event type is not valid for the current parcel status.</response>
    /// <remarks>
    /// Events are used to track parcel movement through the delivery network. The timestamp must be
    /// chronologically valid (not in the future, not before the parcel was created). Location details
    /// (city, state, country) are optional but recommended for tracking accuracy. The event is appended
    /// to the parcel's tracking history and can be retrieved via the Get Event History endpoint.
    /// The event type must represent a valid status transition from the parcel's current status.
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(typeof(TrackingEventDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TrackingEventDto>> Create(
        int parcelId,
        CreateTrackingEventRequest request)
    {
        try
        {
            var result = await _trackingEventService.CreateAsync(parcelId, request);
            return CreatedAtAction(nameof(GetEventHistory), new { parcelId }, result);
        }
        catch (ParcelNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Parcel Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
        catch (InvalidStatusTransitionException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Status Transition",
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (InvalidOperationException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Event Timestamp",
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>
    /// Retrieves the tracking event history for a parcel, optionally filtered by date range.
    /// </summary>
    /// <param name="parcelId">The parcel ID.</param>
    /// <param name="from">Optional start date for filtering events (inclusive).</param>
    /// <param name="to">Optional end date for filtering events (inclusive).</param>
    /// <returns>List of tracking events ordered by timestamp (oldest first).</returns>
    /// <response code="200">Returns the tracking event history for the parcel.</response>
    /// <response code="400">Invalid date range - 'from' date is after 'to' date.</response>
    /// <response code="404">Parcel with the specified ID was not found.</response>
    /// <remarks>
    /// Returns all tracking events for a parcel in chronological order. If no date filters are
    /// provided, returns the complete history. Date filtering is inclusive - events matching
    /// exactly the 'from' or 'to' dates are included in results. Use this endpoint to display
    /// tracking progress to customers or for audit trails.
    /// </remarks>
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
        catch (ParcelNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Parcel Not Found",
                statusCode: StatusCodes.Status404NotFound);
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
