using Microsoft.AspNetCore.Mvc;
using Asp.Versioning;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;
using ParcelTracking.Api.Responses.Parcels;
using ParcelTracking.Domain.Exceptions;
using ParcelTracking.Application.Helpers;

namespace ParcelTracking.Api.Controllers;

/// <summary>
/// Provides public parcel tracking by tracking number.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Tracking")]
public class TrackingController : ControllerBase
{
    private readonly IParcelService _parcelService;
    private readonly ILogger<TrackingController> _logger;

    public TrackingController(
        IParcelService parcelService,
        ILogger<TrackingController> logger)
    {
        _parcelService = parcelService;
        _logger = logger;
    }

    /// <summary>
    /// Retrieves parcel tracking information by tracking number.
    /// </summary>
    /// <param name="trackingNumber">The parcel's unique tracking number (e.g., PKT-00000001).</param>
    /// <returns>Tracking information including status, location, and delivery details.</returns>
    /// <response code="200">Returns the tracking information for the parcel.</response>
    /// <response code="404">Parcel with the given tracking number was not found.</response>
    /// <remarks>
    /// This endpoint provides customer-facing tracking information without requiring authentication.
    /// Returns the current status, recipient location (city/state only for privacy), weight, ship date,
    /// delivery date (if delivered), days in transit, and delivery status. Use this for public tracking
    /// pages where customers can check their parcel status using only the tracking number.
    /// Response is cached for 60 seconds to reduce database load for frequently-checked tracking numbers.
    /// </remarks>
    [HttpGet("{trackingNumber}")]
    [ResponseCache(CacheProfileName = "RealTime")]
    [ProducesResponseType(typeof(TrackingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TrackingResponse>> GetByTrackingNumber(string trackingNumber)
    {
        try
        {
            var tracking = await _parcelService.GetByTrackingNumberAsync(trackingNumber);
            var response = MapToTrackingResponse(tracking);
            return Ok(response);
        }
        catch (ParcelNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Tracking Number Not Found",
                statusCode: StatusCodes.Status404NotFound,
                extensions: new Dictionary<string, object?>
                {
                    ["trackingNumber"] = ex.TrackingNumber
                });
        }
    }

    private static TrackingResponse MapToTrackingResponse(ParcelTrackingDto dto)
    {
        return new TrackingResponse
        {
            TrackingNumber = dto.TrackingNumber,
            Status = dto.Status,
            RecipientCity = dto.RecipientCity,
            RecipientState = dto.RecipientState,
            Weight = dto.Weight,
            WeightUnit = dto.WeightUnit,
            ShippedAt = dto.CreatedAt,
            DeliveredAt = dto.DeliveredAt,
            DaysInTransit = ParcelCalculations.CalculateDaysInTransit(dto.CreatedAt, dto.DeliveredAt),
            IsDelivered = ParcelCalculations.IsDelivered(dto.Status)
        };
    }
}
