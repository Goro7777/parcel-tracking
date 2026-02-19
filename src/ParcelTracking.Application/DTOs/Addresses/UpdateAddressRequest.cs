using System.ComponentModel.DataAnnotations;
using ParcelTracking.Application.Validation;

namespace ParcelTracking.Application.DTOs.Addresses;

public class UpdateAddressRequest
{
    [Required]
    [StringLength(200)]
    public string Street1 { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Street2 { get; set; }

    [Required]
    [StringLength(100)]
    public string City { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string State { get; set; } = string.Empty;

    [Required]
    [ValidPostalCode]
    public string PostalCode { get; set; } = string.Empty;

    [Required]
    [StringLength(2, MinimumLength = 2)]
    [ValidCountryCode]
    public string CountryCode { get; set; } = string.Empty;

    public bool IsResidential { get; set; }

    [Required]
    [StringLength(150)]
    public string ContactName { get; set; } = string.Empty;

    [StringLength(150)]
    public string? CompanyName { get; set; }

    [Required]
    [Phone]
    public string Phone { get; set; } = string.Empty;

    [EmailAddress]
    public string? Email { get; set; }
}
