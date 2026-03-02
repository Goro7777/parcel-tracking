using System.ComponentModel.DataAnnotations;

namespace ParcelTracking.Application.Validation;

public class RequiredNonWhitespaceAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is null)
            return new ValidationResult($"{context.DisplayName} is required.");

        if (value is string str && string.IsNullOrWhiteSpace(str))
            return new ValidationResult($"{context.DisplayName} cannot be empty or whitespace.");

        return ValidationResult.Success;
    }
}
