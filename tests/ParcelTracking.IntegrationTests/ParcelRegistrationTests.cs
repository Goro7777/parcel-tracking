using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ParcelTracking.Api.Responses.Parcels;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.IntegrationTests;

public class ParcelRegistrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ParcelRegistrationTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedClient();
    }

    [Fact]
    public async Task Register_WithValidAddresses_ReturnsCreatedParcel()
    {
        // Arrange: Create addresses first
        var shipperRequest = new CreateAddressRequest
        {
            Street1 = "123 Sender St",
            City = "New York",
            State = "NY",
            PostalCode = "10001",
            CountryCode = "US",
            IsResidential = false,
            ContactName = "John Doe",
            Phone = "212-555-1234",
            Email = "john@example.com"
        };

        var recipientRequest = new CreateAddressRequest
        {
            Street1 = "456 Receiver Ave",
            City = "Los Angeles",
            State = "CA",
            PostalCode = "90001",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Jane Smith",
            Phone = "310-555-5678",
            Email = "jane@example.com"
        };

        var shipperResponse = await _client.PostAsJsonAsync("/api/v1/addresses", shipperRequest);
        var recipientResponse = await _client.PostAsJsonAsync("/api/v1/addresses", recipientRequest);

        var shipper = await shipperResponse.Content.ReadFromJsonAsync<AddressDto>();
        var recipient = await recipientResponse.Content.ReadFromJsonAsync<AddressDto>();

        var parcelRequest = new RegisterParcelRequest
        {
            ShipperAddressId = shipper!.Id,
            RecipientAddressId = recipient!.Id,
            ServiceType = ServiceType.Standard,
            Description = "Test package",
            Weight = new WeightDto { Value = 2.5m, Unit = WeightUnit.Lb },
            Dimensions = new DimensionsDto { Length = 10, Width = 8, Height = 6, Unit = DimensionUnit.In },
            DeclaredValue = new DeclaredValueDto { Amount = 100.00m, Currency = "USD" },
            ContentItems = new List<ContentItemDto>
            {
                new ContentItemDto
                {
                    HsCode = "8471.30",
                    Description = "Laptop computer",
                    Quantity = 1,
                    UnitValue = 100.00m,
                    Currency = "USD",
                    Weight = 2.5m,
                    WeightUnit = WeightUnit.Lb,
                    CountryOfOrigin = "US"
                }
            }
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/v1/parcels", parcelRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var parcelResponse = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.NotNull(parcelResponse);
        Assert.NotNull(parcelResponse.TrackingNumber);
        Assert.Equal(ParcelStatus.LabelCreated, parcelResponse.Status);
    }

    [Fact]
    public async Task Register_WithMissingShipperAddress_ReturnsNotFound()
    {
        // Arrange: Create only recipient address
        var recipientRequest = new CreateAddressRequest
        {
            Street1 = "456 Receiver Ave",
            City = "Los Angeles",
            State = "CA",
            PostalCode = "90001",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Jane Smith",
            Phone = "310-555-5678",
            Email = "jane@example.com"
        };

        var recipientResponse = await _client.PostAsJsonAsync("/api/v1/addresses", recipientRequest);
        var recipient = await recipientResponse.Content.ReadFromJsonAsync<AddressDto>();

        var parcelRequest = new RegisterParcelRequest
        {
            ShipperAddressId = 99999, // Non-existent ID
            RecipientAddressId = recipient!.Id,
            ServiceType = ServiceType.Standard,
            Description = "Test package",
            Weight = new WeightDto { Value = 2.5m, Unit = WeightUnit.Lb },
            Dimensions = new DimensionsDto { Length = 10, Width = 8, Height = 6, Unit = DimensionUnit.In },
            DeclaredValue = new DeclaredValueDto { Amount = 100.00m, Currency = "USD" },
            ContentItems = new List<ContentItemDto>
            {
                new ContentItemDto
                {
                    HsCode = "8471.30",
                    Description = "Laptop computer",
                    Quantity = 1,
                    UnitValue = 100.00m,
                    Currency = "USD",
                    Weight = 2.5m,
                    WeightUnit = WeightUnit.Lb,
                    CountryOfOrigin = "US"
                }
            }
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/v1/parcels", parcelRequest);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var problemDetails = await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.NotNull(problemDetails);
        Assert.Equal("Address Not Found", problemDetails.Title);
        Assert.Contains("99999", problemDetails.Detail);
    }
}
