using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Domain.Exceptions;

namespace ParcelTracking.Api.ExceptionHandlers;

public class TerminalStateExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not ParcelInTerminalStateException ex)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        await httpContext.Response.WriteAsJsonAsync(new
        {
            error = "terminal_state",
            message = ex.Message,
            parcelId = ex.ParcelId,
            currentStatus = ex.Status.ToString()
        }, cancellationToken);

        return true;
    }
}
