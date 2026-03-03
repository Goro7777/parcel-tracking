using Microsoft.AspNetCore.Mvc;
using Asp.Versioning;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.Services;
using ParcelTracking.Api.Responses.Addresses;
using ParcelTracking.Domain.Exceptions;

namespace ParcelTracking.Api.Controllers;

/// <summary>
/// Manages address entities for shipper and recipient information.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Tags("Addresses")]
public class AddressesController : ControllerBase
{
    private readonly IAddressService _addressService;
    private readonly ILogger<AddressesController> _logger;

    public AddressesController(
        IAddressService addressService,
        ILogger<AddressesController> logger)
    {
        _addressService = addressService;
        _logger = logger;
    }

    /// <summary>
    /// Retrieves a paginated list of all addresses.
    /// </summary>
    /// <param name="page">The page number (1-based).</param>
    /// <param name="pageSize">Number of addresses per page (max 50).</param>
    /// <returns>A paginated list of addresses.</returns>
    /// <response code="200">Returns the list of addresses.</response>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AddressResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AddressResponse>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var result = await _addressService.GetAllAsync(page, pageSize);

        var response = new PagedResult<AddressResponse>
        {
            Items = result.Items.Select(MapToAddressResponse).ToList(),
            TotalCount = result.TotalCount,
            Page = result.Page,
            PageSize = result.PageSize
        };

        return Ok(response);
    }

    /// <summary>
    /// Retrieves a specific address by its ID.
    /// </summary>
    /// <param name="id">The address ID.</param>
    /// <returns>The address details.</returns>
    /// <response code="200">Returns the address.</response>
    /// <response code="404">Address not found.</response>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(AddressResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AddressResponse>> GetById(int id)
    {
        try
        {
            var address = await _addressService.GetByIdAsync(id);
            return Ok(MapToAddressResponse(address));
        }
        catch (AddressNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Address Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
    }

    /// <summary>
    /// Creates a new address.
    /// </summary>
    /// <param name="request">The address creation details.</param>
    /// <returns>The newly created address.</returns>
    /// <response code="201">Address created successfully.</response>
    /// <response code="400">Invalid request data.</response>
    [HttpPost]
    [ProducesResponseType(typeof(AddressResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AddressResponse>> Create(CreateAddressRequest request)
    {
        var address = await _addressService.CreateAsync(request);

        return CreatedAtAction(nameof(GetById), new { id = address.Id }, MapToAddressResponse(address));
    }

    /// <summary>
    /// Updates an existing address.
    /// </summary>
    /// <param name="id">The address ID.</param>
    /// <param name="request">The updated address details.</param>
    /// <returns>The updated address.</returns>
    /// <response code="200">Address updated successfully.</response>
    /// <response code="404">Address not found.</response>
    /// <response code="400">Invalid request data.</response>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(AddressResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AddressResponse>> Update(int id, UpdateAddressRequest request)
    {
        try
        {
            var address = await _addressService.UpdateAsync(id, request);
            return Ok(MapToAddressResponse(address));
        }
        catch (AddressNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Address Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
    }

    /// <summary>
    /// Deletes an address.
    /// </summary>
    /// <param name="id">The address ID.</param>
    /// <returns>No content on success.</returns>
    /// <response code="204">Address deleted successfully.</response>
    /// <response code="404">Address with the specified ID was not found.</response>
    /// <response code="409">Address cannot be deleted because it is referenced by existing parcels.</response>
    /// <remarks>
    /// Addresses that are currently in use as shipper or recipient addresses for any parcel
    /// cannot be deleted to maintain data integrity. The operation will return 409 Conflict
    /// if deletion is attempted on an address with existing parcel references.
    /// </remarks>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _addressService.DeleteAsync(id);
            return NoContent();
        }
        catch (AddressNotFoundException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Address Not Found",
                statusCode: StatusCodes.Status404NotFound);
        }
        catch (InvalidOperationException ex)
        {
            return Problem(
                detail: ex.Message,
                title: "Conflict",
                statusCode: StatusCodes.Status409Conflict);
        }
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
}
