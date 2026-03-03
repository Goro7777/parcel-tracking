// NOTE: This file is kept for demonstration purposes only.
// Global exception handlers are useful for framework-level or frequently-thrown exceptions.
// However, for domain-specific exceptions with limited scope, explicit try-catch blocks
// in controllers provide better transparency and consistency with the rest of the codebase.
//
// This handler is no longer registered in Program.cs. See ParcelsController.Patch() for
// the explicit exception handling implementation.

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Domain.Exceptions;

namespace ParcelTracking.Api.ExceptionHandlers;

public class InvalidStatusTransitionExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not InvalidStatusTransitionException ex)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        await httpContext.Response.WriteAsJsonAsync(new
        {
            error = "invalid_transition",
            message = ex.Message,
            currentStatus = ex.CurrentStatus.ToString(),
            requestedStatus = ex.RequestedStatus.ToString(),
            allowedStatuses = ex.AllowedStatuses.Select(s => s.ToString())
        }, cancellationToken);

        return true;
    }
}
