using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;
using ParcelTracking.Api.Responses.Parcels;
using ParcelTracking.Api.Responses.Addresses;
using ParcelTracking.Domain.Exceptions;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ParcelsController : ControllerBase
{
    private readonly IParcelService _parcelService;
    private readonly ILogger<ParcelsController> _logger;

    public ParcelsController(
        IParcelService parcelService,
        ILogger<ParcelsController> logger)
    {
        _parcelService = parcelService;
        _logger = logger;
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ParcelDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        try
        {
            var parcel = await _parcelService.GetByIdAsync(id);
            var response = MapToDetailResponse(parcel);
            return Ok(response);
        }
        catch (ParcelNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Parcel Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
    }

    [HttpPost]
    [ProducesResponseType(typeof(ParcelDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Register(RegisterParcelRequest request)
    {
        try
        {
            var response = await _parcelService.RegisterAsync(request);

            return Created($"/api/parcels/{response.TrackingNumber}", response);
        }
        catch (ArgumentException ex)
        {
            // Address validation errors → 404 (resource not found)
            if (ex.ParamName == nameof(request.ShipperAddressId) ||
                ex.ParamName == nameof(request.RecipientAddressId))
            {
                return NotFound(new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "Address Not Found",
                    Detail = ex.Message,
                    Instance = HttpContext.Request.Path
                });
            }

            // Content item validation errors → 400 (bad request)
            if (ex.ParamName == nameof(request.ContentItems))
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Invalid Content Items",
                    Detail = ex.Message,
                    Instance = HttpContext.Request.Path
                });
            }

            throw;
        }
    }

    private static ParcelDetailResponse MapToDetailResponse(ParcelDto dto)
    {
        return new ParcelDetailResponse
        {
            Id = dto.Id,
            TrackingNumber = dto.TrackingNumber,
            Status = dto.Status,
            Weight = dto.Weight.Value,
            WeightUnit = dto.Weight.Unit,
            Description = dto.Description,
            ShipperAddress = MapToAddressResponse(dto.ShipperAddress),
            RecipientAddress = MapToAddressResponse(dto.RecipientAddress),
            ContentItems = dto.ContentItems.Select(MapToContentItemResponse).ToList(),
            CreatedAt = dto.CreatedAt,
            DeliveredAt = dto.DeliveredAt,
            DaysInTransit = CalculateDaysInTransit(dto.CreatedAt, dto.DeliveredAt),
            IsDelivered = dto.Status == ParcelTracking.Domain.Enums.ParcelStatus.Delivered
        };
    }

    private static AddressResponse MapToAddressResponse(AddressDto dto)
    {
        return new AddressResponse
        {
            Id = dto.Id,
            Street1 = dto.Street1,
            Street2 = dto.Street2,
            City = dto.City,
            State = dto.State,
            PostalCode = dto.PostalCode,
            CountryCode = dto.CountryCode,
            ContactName = dto.ContactName,
            Phone = dto.Phone
        };
    }

    private static ContentItemResponse MapToContentItemResponse(ContentItemDto dto)
    {
        return new ContentItemResponse
        {
            HsCode = dto.HsCode,
            Description = dto.Description,
            Quantity = dto.Quantity,
            UnitValue = dto.UnitValue,
            Currency = dto.Currency,
            Weight = dto.Weight,
            WeightUnit = dto.WeightUnit,
            CountryOfOrigin = dto.CountryOfOrigin
        };
    }

    private static int CalculateDaysInTransit(DateTimeOffset createdAt, DateTimeOffset? deliveredAt)
    {
        var endDate = deliveredAt ?? DateTimeOffset.UtcNow;
        return (int)(endDate - createdAt).TotalDays;
    }
}
