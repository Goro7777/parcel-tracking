using System.ComponentModel.DataAnnotations;

namespace ParcelTracking.Application.Validation;

public class ValidBase64Attribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is null)
            return ValidationResult.Success;

        if (value is string base64)
        {
            try
            {
                Convert.FromBase64String(base64);
                return ValidationResult.Success;
            }
            catch (FormatException)
            {
                return new ValidationResult($"{context.DisplayName} must be valid base64.");
            }
        }

        return new ValidationResult($"{context.DisplayName} must be a string.");
    }
}
