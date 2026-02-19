using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace ParcelTracking.Application.Validation;

public class ValidPostalCodeAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var instance = context.ObjectInstance;
        var countryCodeProp = instance.GetType().GetProperty("CountryCode");
        var countryCode = countryCodeProp?.GetValue(instance) as string;

        if (value is not string postalCode || string.IsNullOrWhiteSpace(postalCode))
            return new ValidationResult("Postal code is required.");

        var pattern = countryCode switch
        {
            "US" => @"^\d{5}(-\d{4})?$",
            "CA" => @"^[A-Z]\d[A-Z]\s?\d[A-Z]\d$",
            "GB" => @"^[A-Z]{1,2}\d[A-Z\d]?\s?\d[A-Z]{2}$",
            "DE" => @"^\d{5}$",
            "FR" => @"^\d{5}$",
            "AU" => @"^\d{4}$",
            "JP" => @"^\d{3}-?\d{4}$",
            "BR" => @"^\d{5}-?\d{3}$",
            _ => @"^.{2,20}$"
        };

        if (!Regex.IsMatch(postalCode, pattern))
            return new ValidationResult(
                $"Postal code '{postalCode}' is not valid for country '{countryCode}'.");

        return ValidationResult.Success;
    }
}
