using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Services;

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

    [HttpPost]
    [ProducesResponseType(typeof(ParcelResponse), StatusCodes.Status201Created)]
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
}
