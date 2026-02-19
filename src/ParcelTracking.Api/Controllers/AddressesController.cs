using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Application.Services;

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
        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<AddressResponse>> GetById(int id)
    {
        var address = await _addressService.GetByIdAsync(id);

        if (address is null)
            return NotFound();

        return Ok(address);
    }

    [HttpPost]
    public async Task<ActionResult<AddressResponse>> Create(CreateAddressRequest request)
    {
        var address = await _addressService.CreateAsync(request);

        return CreatedAtAction(nameof(GetById), new { id = address.Id }, address);
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<AddressResponse>> Update(int id, UpdateAddressRequest request)
    {
        var address = await _addressService.UpdateAsync(id, request);

        if (address is null)
            return NotFound();

        return Ok(address);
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
}
