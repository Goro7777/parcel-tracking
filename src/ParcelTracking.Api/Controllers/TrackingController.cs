using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;
using ParcelTracking.Api.Responses.Parcels;
using ParcelTracking.Domain.Exceptions;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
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

    [HttpGet("{trackingNumber}")]
    [ProducesResponseType(typeof(TrackingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByTrackingNumber(string trackingNumber)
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
            DaysInTransit = CalculateDaysInTransit(dto.CreatedAt, dto.DeliveredAt),
            IsDelivered = dto.Status == ParcelTracking.Domain.Enums.ParcelStatus.Delivered
        };
    }

    private static int CalculateDaysInTransit(DateTimeOffset createdAt, DateTimeOffset? deliveredAt)
    {
        var endDate = deliveredAt ?? DateTimeOffset.UtcNow;
        return (int)(endDate - createdAt).TotalDays;
    }
}
