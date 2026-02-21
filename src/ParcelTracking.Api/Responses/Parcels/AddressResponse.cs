namespace ParcelTracking.Api.Responses.Parcels;

public class AddressResponse
{
    public int Id { get; set; }
    public string Street1 { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty;
    public string? ContactName { get; set; }
    public string? Phone { get; set; }
}
