using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.JsonPatch;
using Microsoft.AspNetCore.Mvc;
using Asp.Versioning;
using ParcelTracking.Application.DTOs.DeliveryConfirmations;
using ParcelTracking.Application.DTOs.DeliveryEstimation;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;
using ParcelTracking.Api.Responses.Parcels;
using ParcelTracking.Api.Responses.Addresses;
using ParcelTracking.Api.Mappers;
using ParcelTracking.Domain.Exceptions;
using ParcelTracking.Application.Helpers;
using AddressDto = ParcelTracking.Application.DTOs.Addresses.AddressDto;

namespace ParcelTracking.Api.Controllers;

/// <summary>
/// Manages parcel registration, tracking, and lifecycle operations.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Parcels")]
[Authorize]
public class ParcelsController : ControllerBase
{
    private readonly IParcelService _parcelService;
    private readonly IDeliveryConfirmationService _deliveryConfirmationService;
    private readonly ILogger<ParcelsController> _logger;

    public ParcelsController(
        IParcelService parcelService,
        IDeliveryConfirmationService deliveryConfirmationService,
        ILogger<ParcelsController> logger)
    {
        _parcelService = parcelService;
        _deliveryConfirmationService = deliveryConfirmationService;
        _logger = logger;
    }

    /// <summary>
    /// Retrieves all parcels currently in exception status.
    /// </summary>
    /// <returns>List of parcels in exception status, ordered by oldest first.</returns>
    /// <response code="200">Returns the list of exception parcels.</response>
    [HttpGet("exceptions")]
    [ProducesResponseType(typeof(List<ParcelDetailResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ParcelDetailResponse>>> GetExceptionParcels()
    {
        var parcels = await _parcelService.GetExceptionParcelsAsync();
        var response = parcels.Select(MapToDetailResponse).ToList();
        return Ok(response);
    }

    /// <summary>
    /// Retrieves a parcel by its numeric ID.
    /// </summary>
    /// <param name="id">The parcel ID.</param>
    /// <returns>The parcel details including addresses and content items.</returns>
    /// <response code="200">Returns the parcel details.</response>
    /// <response code="404">Parcel not found.</response>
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

    /// <summary>
    /// Searches for parcels based on filter criteria with cursor-based pagination.
    /// </summary>
    /// <param name="searchParams">Search filters including status, service type, date range, and sorting options.</param>
    /// <returns>Paginated list of parcels matching the search criteria.</returns>
    /// <response code="200">Returns the search results.</response>
    /// <response code="400">Invalid search parameters.</response>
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

    /// <summary>
    /// Registers a new parcel in the tracking system.
    /// </summary>
    /// <param name="request">The parcel registration details including addresses, weight, dimensions, and content items.</param>
    /// <returns>The newly created parcel with its assigned tracking number.</returns>
    /// <response code="201">Parcel registered successfully with a unique tracking number.</response>
    /// <response code="400">Validation failed - invalid content items, missing HS codes, or weight mismatch.</response>
    /// <response code="404">One or both addresses not found in the system.</response>
    /// <remarks>
    /// The parcel is created with status LabelCreated. A unique tracking number is automatically
    /// generated. Content items must include valid HS codes for customs. The sum of content item
    /// weights must match the declared parcel weight within 5% tolerance.
    /// </remarks>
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

    /// <summary>
    /// Partially updates a parcel using JSON Patch operations.
    /// </summary>
    /// <param name="id">The parcel ID.</param>
    /// <param name="patchDoc">JSON Patch document with operations (replace, add, remove).</param>
    /// <returns>The updated parcel.</returns>
    /// <response code="200">Parcel updated successfully.</response>
    /// <response code="400">Invalid patch operation - attempting to modify a field that is not patchable (only status, description, and serviceType are allowed).</response>
    /// <response code="404">Parcel with the specified ID was not found.</response>
    /// <response code="422">Invalid status transition or parcel is in a terminal state (Delivered/Returned).</response>
    /// <remarks>
    /// Supports updating Status, Description, and ServiceType fields via JSON Patch operations.
    /// Attempting to patch other fields (weight, dimensions, addresses, tracking number, etc.) will result in 400 Bad Request.
    /// Status transitions must follow the parcel lifecycle rules:
    /// - LabelCreated ? PickedUp ? InTransit ? OutForDelivery ? Delivered
    /// - Exception status can be entered from InTransit or OutForDelivery
    /// - Terminal states (Delivered, Returned) cannot be changed
    /// Invalid transitions will result in 422 Unprocessable Entity response.
    /// </remarks>
    [HttpPatch("{id:int}")]
    [Consumes("application/json-patch+json")]
    [ProducesResponseType(typeof(ParcelDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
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
        catch (ParcelInTerminalStateException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Parcel In Terminal State",
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (InvalidStatusTransitionException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Status Transition",
                statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (ArgumentException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Patch Operation",
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>
    /// Reports a delivery exception for a parcel.
    /// </summary>
    /// <param name="id">The parcel ID.</param>
    /// <param name="request">The exception reason (e.g., RecipientUnavailable, AddressNotFound, WeatherDelay).</param>
    /// <returns>The updated parcel with incremented delivery attempt count.</returns>
    /// <response code="200">Exception reported successfully, parcel moved to Exception status.</response>
    /// <response code="400">Parcel not eligible for exception - must be in InTransit or OutForDelivery status.</response>
    /// <response code="404">Parcel with the specified ID was not found.</response>
    /// <remarks>
    /// Only parcels in InTransit or OutForDelivery status can have exceptions reported.
    /// The delivery attempt count is automatically incremented. After 3 failed attempts,
    /// the parcel is automatically returned to sender on the next retry attempt.
    /// </remarks>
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

    /// <summary>
    /// Retries delivery for a parcel in exception status.
    /// </summary>
    /// <param name="id">The parcel ID.</param>
    /// <param name="request">The new estimated delivery date for the retry attempt.</param>
    /// <returns>The updated parcel transitioned back to InTransit status.</returns>
    /// <response code="200">Retry scheduled successfully, parcel moved back to InTransit.</response>
    /// <response code="400">Max delivery attempts reached (3 attempts) - parcel automatically returned to sender, or invalid date provided.</response>
    /// <response code="404">Parcel with the specified ID was not found.</response>
    /// <remarks>
    /// Only parcels in Exception status can be retried. The parcel is moved back to InTransit status
    /// with an updated estimated delivery date. After 3 failed delivery attempts, attempting a retry
    /// will automatically transition the parcel to Returned status and return a 400 Bad Request response
    /// with details about the max attempts reached. The new estimated delivery date must be in the future.
    /// </remarks>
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

    /// <summary>
    /// Creates a delivery confirmation for a delivered parcel.
    /// </summary>
    /// <param name="trackingNumber">The parcel's unique tracking number.</param>
    /// <param name="request">Delivery confirmation details including recipient name, location, signature, and timestamp.</param>
    /// <returns>The created delivery confirmation with proof of delivery.</returns>
    /// <response code="201">Delivery confirmation created successfully and parcel ActualDeliveryDate updated.</response>
    /// <response code="400">Invalid request - delivery date in the future, signature not valid base64, or parcel not eligible for delivery.</response>
    /// <response code="404">Parcel with the given tracking number was not found.</response>
    /// <response code="409">Delivery confirmation already exists for this parcel - duplicates not allowed.</response>
    /// <remarks>
    /// Creates a delivery confirmation and transitions the parcel to Delivered status. Parcels must be
    /// in InTransit or OutForDelivery status to confirm delivery. The confirmation includes who received
    /// the parcel, where it was delivered, and optionally a base64-encoded signature image. The delivery
    /// timestamp cannot be in the future. Each parcel can only have one delivery confirmation - attempting
    /// to create a duplicate will result in 409 Conflict. The parcel's ActualDeliveryDate is set to the
    /// provided delivery timestamp.
    /// </remarks>
    [HttpPost("{trackingNumber}/delivery-confirmation")]
    [ProducesResponseType(typeof(DeliveryConfirmationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DeliveryConfirmationDto>> CreateDeliveryConfirmation(
        string trackingNumber,
        [FromBody] CreateDeliveryConfirmationRequest request)
    {
        try
        {
            var result = await _deliveryConfirmationService
                .CreateByTrackingNumberAsync(trackingNumber, request);

            return CreatedAtAction(
                nameof(GetDeliveryConfirmation),
                new { trackingNumber },
                result);
        }
        catch (ParcelNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Parcel Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already exists"))
        {
            return Problem(
                detail: ex.Message,
                title: "Delivery Confirmation Already Exists",
                statusCode: StatusCodes.Status409Conflict);
        }
        catch (InvalidParcelStatusException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Invalid Parcel Status",
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>
    /// Retrieves the delivery confirmation for a delivered parcel.
    /// </summary>
    /// <param name="trackingNumber">The parcel's tracking number.</param>
    /// <returns>The delivery confirmation details.</returns>
    /// <response code="200">Returns the delivery confirmation.</response>
    /// <response code="404">Parcel or confirmation not found.</response>
    [HttpGet("{trackingNumber}/delivery-confirmation")]
    [ProducesResponseType(typeof(DeliveryConfirmationDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeliveryConfirmationDetailDto>> GetDeliveryConfirmation(string trackingNumber)
    {
        try
        {
            var confirmation = await _deliveryConfirmationService
                .GetDetailByTrackingNumberAsync(trackingNumber);

            return Ok(confirmation);
        }
        catch (ParcelNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Parcel Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
        catch (DeliveryConfirmationNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Delivery Confirmation Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
    }

    /// <summary>
    /// Calculates the estimated delivery window for a parcel.
    /// </summary>
    /// <param name="id">The parcel ID.</param>
    /// <returns>Estimated delivery date range with confidence level.</returns>
    /// <response code="200">Returns the delivery estimate.</response>
    /// <response code="404">Parcel not found.</response>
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

    /// <summary>
    /// Recalculates the estimated delivery window based on current parcel progress.
    /// </summary>
    /// <param name="id">The parcel ID.</param>
    /// <returns>Updated delivery estimate and persists to database.</returns>
    /// <response code="200">Returns the recalculated delivery estimate.</response>
    /// <response code="404">Parcel not found.</response>
    /// <remarks>
    /// Uses the latest tracking event timestamp to calculate remaining transit time.
    /// Updates the parcel's EstimatedDeliveryDate field in the database.
    /// </remarks>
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
            ShipperAddress = dto.ShipperAddress.ToResponse(),
            RecipientAddress = dto.RecipientAddress.ToResponse(),
            ContentItems = dto.ContentItems.Select(MapToContentItemResponse).ToList(),
            CreatedAt = dto.CreatedAt,
            DeliveredAt = dto.DeliveredAt,
            DaysInTransit = ParcelCalculations.CalculateDaysInTransit(dto.CreatedAt, dto.DeliveredAt),
            IsDelivered = ParcelCalculations.IsDelivered(dto.Status)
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
