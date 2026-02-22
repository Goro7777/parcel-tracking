using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[Route("api/parcels/{parcelId}/events")]
public class TrackingEventsController : ControllerBase
{
    private readonly ITrackingEventService _trackingEventService;

    public TrackingEventsController(ITrackingEventService trackingEventService)
    {
        _trackingEventService = trackingEventService;
    }

    [HttpPost]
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

    [HttpGet]
    public async Task<ActionResult<List<TrackingEventDto>>> GetEventHistory(int parcelId)
    {
        // Placeholder for lesson 3
        throw new NotImplementedException();
    }
}
