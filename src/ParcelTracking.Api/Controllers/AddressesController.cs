using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Application.Services;
using ParcelTracking.Api.Responses.Addresses;

namespace ParcelTracking.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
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

    [HttpGet]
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

    [HttpGet("{id}")]
    public async Task<ActionResult<AddressResponse>> GetById(int id)
    {
        var address = await _addressService.GetByIdAsync(id);

        if (address is null)
            return NotFound();

        return Ok(MapToAddressResponse(address));
    }

    [HttpPost]
    public async Task<ActionResult<AddressResponse>> Create(CreateAddressRequest request)
    {
        var address = await _addressService.CreateAsync(request);

        return CreatedAtAction(nameof(GetById), new { id = address.Id }, MapToAddressResponse(address));
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<AddressResponse>> Update(int id, UpdateAddressRequest request)
    {
        var address = await _addressService.UpdateAsync(id, request);

        if (address is null)
            return NotFound();

        return Ok(MapToAddressResponse(address));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var deleted = await _addressService.DeleteAsync(id);

            if (!deleted)
                return NotFound();

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ProblemDetails
            {
                Status = 409,
                Title = "Conflict",
                Detail = ex.Message
            });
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
