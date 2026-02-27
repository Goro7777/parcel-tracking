using Microsoft.AspNetCore.JsonPatch;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.DTOs.DeliveryConfirmations;
using ParcelTracking.Application.DTOs.DeliveryEstimation;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;
using ParcelTracking.Api.Responses.Parcels;
using ParcelTracking.Api.Responses.Addresses;
using ParcelTracking.Domain.Exceptions;
using ParcelTracking.Application.Helpers;
using ParcelTracking.Application.Data;
using AddressDto = ParcelTracking.Application.DTOs.Addresses.AddressDto;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ParcelsController : ControllerBase
{
    private readonly IParcelService _parcelService;
    private readonly IDeliveryConfirmationService _deliveryConfirmationService;
    private readonly IParcelTrackingDbContext _db;
    private readonly ILogger<ParcelsController> _logger;

    public ParcelsController(
        IParcelService parcelService,
        IDeliveryConfirmationService deliveryConfirmationService,
        IParcelTrackingDbContext db,
        ILogger<ParcelsController> logger)
    {
        _parcelService = parcelService;
        _deliveryConfirmationService = deliveryConfirmationService;
        _db = db;
        _logger = logger;
    }

    [HttpGet("exceptions")]
    [ProducesResponseType(typeof(List<ParcelDetailResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ParcelDetailResponse>>> GetExceptionParcels()
    {
        var parcels = await _parcelService.GetExceptionParcelsAsync();
        var response = parcels.Select(MapToDetailResponse).ToList();
        return Ok(response);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ParcelDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ParcelDetailResponse>> GetById(int id)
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

    [HttpGet]
    [ResponseCache(Duration = 30, VaryByQueryKeys = ["*"])]
    [ProducesResponseType(typeof(PagedResult<ParcelDetailResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ParcelDetailResponse>>> Search([FromQuery] ParcelSearchParams searchParams)
    {
        try
        {
            var result = await _parcelService.SearchParcelsAsync(searchParams);

            var response = new PagedResult<ParcelDetailResponse>
            {
                Items = result.Items.Select(MapToDetailResponse).ToList(),
                TotalCount = result.TotalCount,
                PageSize = result.PageSize,
                Cursor = result.Cursor,
                NextCursor = result.NextCursor,
                HasNextPage = result.HasNextPage
            };

            return Ok(response);
        }
        catch (ArgumentException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Search Parameters",
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost]
    [ProducesResponseType(typeof(ParcelDetailResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ParcelDetailResponse>> Register(RegisterParcelRequest request)
    {
        try
        {
            var parcel = await _parcelService.RegisterAsync(request);
            var response = MapToDetailResponse(parcel);

            return Created($"/api/parcels/{response.TrackingNumber}", response);
        }
        catch (AddressNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Address Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
        catch (ArgumentException ex) when (ex.ParamName == nameof(request.ContentItems))
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Content Items",
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPatch("{id:int}")]
    [Consumes("application/json-patch+json")]
    [ProducesResponseType(typeof(ParcelDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ParcelDetailResponse>> Patch(
        int id,
        [FromBody] JsonPatchDocument<ParcelPatchModel> patchDoc)
    {
        try
        {
            var parcel = await _parcelService.UpdateAsync(id, patchDoc);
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

    [HttpPost("{id:int}/exception")]
    [ProducesResponseType(typeof(ParcelDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ParcelDetailResponse>> ReportException(
        [FromRoute] int id,
        [FromBody] ReportExceptionRequest request)
    {
        try
        {
            var parcel = await _parcelService.ReportExceptionAsync(id, request.Reason);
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
        catch (InvalidParcelStatusException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Parcel Status",
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("{id:int}/retry")]
    [ProducesResponseType(typeof(ParcelDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ParcelDetailResponse>> RetryDelivery(
        [FromRoute] int id,
        [FromBody] RetryDeliveryRequest request)
    {
        try
        {
            var parcel = await _parcelService.RetryDeliveryAsync(id, request);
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
        catch (InvalidParcelStatusException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Parcel Status",
                statusCode: StatusCodes.Status400BadRequest);
        }
        catch (MaxDeliveryAttemptsReachedException ex)
        {
            var parcel = await _parcelService.GetByIdAsync(ex.ParcelId);
            var response = MapToDetailResponse(parcel);

            return BadRequest(new
            {
                message = ex.Message,
                parcel = response
            });
        }
        catch (ArgumentException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Request",
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPost("{trackingNumber}/delivery-confirmation")]
    [ProducesResponseType(typeof(DeliveryConfirmationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateDeliveryConfirmation(
        string trackingNumber,
        [FromBody] CreateDeliveryConfirmationRequest request)
    {
        // Input validation
        if (string.IsNullOrWhiteSpace(request.ReceivedBy))
            return BadRequest(new { message = "'ReceivedBy' is required." });

        if (string.IsNullOrWhiteSpace(request.DeliveryLocation))
            return BadRequest(new { message = "'DeliveryLocation' is required." });

        if (request.DeliveredAt > DateTimeOffset.UtcNow)
            return BadRequest(new { message = "'DeliveredAt' cannot be in the future." });

        if (request.SignatureImage is not null)
        {
            try
            {
                Convert.FromBase64String(request.SignatureImage);
            }
            catch (FormatException)
            {
                return BadRequest(new { message = "'SignatureImage' is not valid base64." });
            }
        }

        // Lookup parcel by tracking number
        var parcel = await _db.Parcels
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel is null)
            return NotFound(new { message = $"Parcel '{trackingNumber}' not found." });

        // Call service to handle business logic
        try
        {
            var result = await _deliveryConfirmationService.CreateAsync(parcel.Id, request);
            return CreatedAtAction(
                nameof(GetById),
                new { id = parcel.Id },
                result);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already exists"))
        {
            return Conflict(new { message = ex.Message, trackingNumber });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("{trackingNumber}/delivery-confirmation")]
    [ProducesResponseType(typeof(DeliveryConfirmationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDeliveryConfirmation(string trackingNumber)
    {
        var parcel = await _db.Parcels
            .FirstOrDefaultAsync(p => p.TrackingNumber == trackingNumber);

        if (parcel is null)
        {
            return NotFound(new
            {
                message = $"Parcel '{trackingNumber}' not found."
            });
        }

        var confirmation = await _deliveryConfirmationService.GetDetailByParcelIdAsync(parcel.Id);

        if (confirmation is null)
        {
            return NotFound(new
            {
                message = $"No delivery confirmation exists for parcel '{trackingNumber}'."
            });
        }

        return Ok(confirmation);
    }

    [HttpGet("{id:int}/delivery-estimate")]
    [ProducesResponseType(typeof(EstimatedDeliveryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EstimatedDeliveryDto>> GetDeliveryEstimate(int id)
    {
        try
        {
            var estimate = await _parcelService.CalculateEstimatedDeliveryAsync(id);
            return Ok(estimate);
        }
        catch (ParcelNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Parcel Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
    }

    [HttpPut("{id:int}/delivery-estimate/recalculate")]
    [ProducesResponseType(typeof(EstimatedDeliveryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EstimatedDeliveryDto>> RecalculateDeliveryEstimate(int id)
    {
        try
        {
            var estimate = await _parcelService.RecalculateEstimatedDeliveryAsync(id);
            return Ok(estimate);
        }
        catch (ParcelNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Parcel Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
    }

    private static ParcelDetailResponse MapToDetailResponse(ParcelDto dto)
    {
        return new ParcelDetailResponse
        {
            Id = dto.Id,
            TrackingNumber = dto.TrackingNumber,
            Status = dto.Status,
            ServiceType = dto.ServiceType,
            Weight = dto.Weight.Value,
            WeightUnit = dto.Weight.Unit,
            Description = dto.Description,
            ShipperAddress = MapToAddressResponse(dto.ShipperAddress),
            RecipientAddress = MapToAddressResponse(dto.RecipientAddress),
            ContentItems = dto.ContentItems.Select(MapToContentItemResponse).ToList(),
            CreatedAt = dto.CreatedAt,
            DeliveredAt = dto.DeliveredAt,
            DaysInTransit = ParcelCalculations.CalculateDaysInTransit(dto.CreatedAt, dto.DeliveredAt),
            IsDelivered = ParcelCalculations.IsDelivered(dto.Status)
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
}
