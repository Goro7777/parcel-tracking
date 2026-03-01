using System.ComponentModel.DataAnnotations;
using ParcelTracking.Application.Validation;

namespace ParcelTracking.Application.DTOs.Addresses;

/// <summary>
/// Request to create a new address.
/// </summary>
public class CreateAddressRequest
{
    /// <summary>
    /// Primary street address line.
    /// </summary>
    /// <example>123 Main Street</example>
    [Required]
    [StringLength(200)]
    public string Street1 { get; set; } = string.Empty;

    /// <summary>
    /// Optional secondary street address line (apartment, suite, etc.).
    /// </summary>
    /// <example>Apt 4B</example>
    [StringLength(200)]
    public string? Street2 { get; set; }

    /// <summary>
    /// City name.
    /// </summary>
    /// <example>New York</example>
    [Required]
    [StringLength(100)]
    public string City { get; set; } = string.Empty;

    /// <summary>
    /// State or province code.
    /// </summary>
    /// <example>NY</example>
    [Required]
    [StringLength(100)]
    public string State { get; set; } = string.Empty;

    /// <summary>
    /// Postal or ZIP code.
    /// </summary>
    /// <example>10001</example>
    [Required]
    [ValidPostalCode]
    public string PostalCode { get; set; } = string.Empty;

    /// <summary>
    /// ISO 3166-1 alpha-2 country code.
    /// </summary>
    /// <example>US</example>
    [Required]
    [StringLength(2, MinimumLength = 2)]
    [ValidCountryCode]
    public string CountryCode { get; set; } = string.Empty;

    /// <summary>
    /// Indicates if the address is residential (true) or commercial (false).
    /// </summary>
    /// <example>true</example>
    public bool IsResidential { get; set; }

    /// <summary>
    /// Contact person name.
    /// </summary>
    /// <example>John Doe</example>
    [Required]
    [StringLength(150)]
    public string ContactName { get; set; } = string.Empty;

    /// <summary>
    /// Company name (if commercial address).
    /// </summary>
    /// <example>Acme Corp</example>
    [StringLength(150)]
    public string? CompanyName { get; set; }

    /// <summary>
    /// Contact phone number.
    /// </summary>
    /// <example>+1-555-123-4567</example>
    [Required]
    [Phone]
    public string Phone { get; set; } = string.Empty;

    /// <summary>
    /// Contact email address.
    /// </summary>
    /// <example>john.doe@example.com</example>
    [EmailAddress]
    public string? Email { get; set; }
}
