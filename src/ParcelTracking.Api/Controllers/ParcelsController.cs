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
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Address Not Found",
                Detail = ex.Message,
                Instance = HttpContext.Request.Path
            });
        }
    }
}
