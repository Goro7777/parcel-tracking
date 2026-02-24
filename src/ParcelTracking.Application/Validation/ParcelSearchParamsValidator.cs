using System.ComponentModel.DataAnnotations;
using ParcelTracking.Application.DTOs.Parcels;

namespace ParcelTracking.Application.Validation;

public static class ParcelSearchParamsValidator
{
    public static void Validate(ParcelSearchParams searchParams)
    {
        if (searchParams.PageSize < 1)
            searchParams.PageSize = 1;

        if (searchParams.PageSize > 100)
            searchParams.PageSize = 100;

        if (searchParams.CreatedFrom.HasValue &&
            searchParams.CreatedTo.HasValue &&
            searchParams.CreatedFrom > searchParams.CreatedTo)
        {
            throw new ValidationException(
                "CreatedFrom must be before CreatedTo");
        }
    }
}
