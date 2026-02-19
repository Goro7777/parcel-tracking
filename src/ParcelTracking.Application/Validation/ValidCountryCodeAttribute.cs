using System.ComponentModel.DataAnnotations;

namespace ParcelTracking.Application.Validation;

public class ValidCountryCodeAttribute : ValidationAttribute
{
    private static readonly HashSet<string> ValidCodes = new(StringComparer.Ordinal)
    {
        "US", "CA", "MX", "GB", "DE", "FR", "ES", "IT", "NL", "BE",
        "AU", "NZ", "JP", "KR", "CN", "IN", "BR", "AR", "CL", "CO",
        "SE", "NO", "DK", "FI", "PL", "CZ", "AT", "CH", "IE", "PT"
    };

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is string code && ValidCodes.Contains(code))
            return ValidationResult.Success;

        return new ValidationResult($"'{value}' is not a supported country code.");
    }
}
