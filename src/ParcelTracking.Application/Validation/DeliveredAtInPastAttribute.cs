using System.ComponentModel.DataAnnotations;

namespace ParcelTracking.Application.Validation;

public class DeliveredAtInPastAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is DateTimeOffset deliveredAt && deliveredAt > DateTimeOffset.UtcNow)
            return new ValidationResult("DeliveredAt cannot be in the future.");

        return ValidationResult.Success;
    }
}
