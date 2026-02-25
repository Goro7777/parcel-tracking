using Microsoft.AspNetCore.JsonPatch;
using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;
using ParcelTracking.Api.Responses.Parcels;
using ParcelTracking.Api.Responses.Addresses;
using ParcelTracking.Domain.Exceptions;
using ParcelTracking.Application.Helpers;
using AddressDto = ParcelTracking.Application.DTOs.Addresses.AddressDto;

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

    // NOTE: This helper is for demonstration of status transition concepts only.
    // ParcelStatusService is not intended for production use - use ParcelService instead.
    private ActionResult<ParcelDetailResponse> ToActionResult(StatusTransitionResult result)
    {
        if (result.IsSuccess)
        {
            var response = MapToDetailResponse(result.ParcelDto!);
            return Ok(response);
        }

        return result.ErrorType switch
        {
            "not_found" => NotFound(new { error = result.ErrorMessage }),

            "terminal_state" => UnprocessableEntity(new
            {
                error = result.ErrorType,
                message = result.ErrorMessage,
                currentStatus = result.CurrentStatus?.ToString()
            }),

            "invalid_transition" => UnprocessableEntity(new
            {
                error = result.ErrorType,
                message = result.ErrorMessage,
                currentStatus = result.CurrentStatus?.ToString(),
                requestedStatus = result.RequestedStatus?.ToString(),
                allowedStatuses = result.AllowedStatuses?.Select(s => s.ToString())
            }),

            _ => StatusCode(500)
        };
    }
}
