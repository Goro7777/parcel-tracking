using System.ComponentModel.DataAnnotations;

namespace ParcelTracking.Application.Validation;

public class DateRangeValidAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var instance = context.ObjectInstance;
        var fromProperty = instance.GetType().GetProperty("CreatedFrom");
        var toProperty = instance.GetType().GetProperty("CreatedTo");

        var from = fromProperty?.GetValue(instance) as DateTimeOffset?;
        var to = toProperty?.GetValue(instance) as DateTimeOffset?;

        if (from.HasValue && to.HasValue && from > to)
            return new ValidationResult("CreatedFrom must be before CreatedTo.");

        return ValidationResult.Success;
    }
}
