using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Api.Responses.Addresses;
using ParcelTracking.Api.Responses.Parcels;

namespace ParcelTracking.IntegrationTests;

public class AddressEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public AddressEndpointsTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedClient();
    }

    #region Delete Tests - Referential Integrity

    [Fact]
    public async Task Delete_UnusedAddress_ReturnsNoContent()
    {
        // Arrange - Create an address that is NOT used by any parcel
        var addressRequest = new CreateAddressRequest
        {
            Street1 = "789 Unused St",
            City = "Chicago",
            State = "IL",
            PostalCode = "60601",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Unused Address",
            Phone = "312-555-9999",
            Email = "unused@example.com"
        };

        var createResponse = await _client.PostAsJsonAsync("/api/v1/addresses", addressRequest);
        var address = await createResponse.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions);

        // Act - Delete the unused address
        var response = await _client.DeleteAsync($"/api/v1/addresses/{address!.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        // Verify it's actually deleted
        var getResponse = await _client.GetAsync($"/api/v1/addresses/{address.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_AddressUsedByParcel_ReturnsConflict()
    {
        // Arrange - Create addresses and a parcel using them
        var shipperRequest = new CreateAddressRequest
        {
            Street1 = "123 Sender St",
            City = "New York",
            State = "NY",
            PostalCode = "10001",
            CountryCode = "US",
            IsResidential = false,
            ContactName = "Shipper",
            Phone = "212-555-1234",
            Email = "shipper@example.com"
        };

        var recipientRequest = new CreateAddressRequest
        {
            Street1 = "456 Receiver Ave",
            City = "Los Angeles",
            State = "CA",
            PostalCode = "90001",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Recipient",
            Phone = "310-555-5678",
            Email = "recipient@example.com"
        };

        var shipperResponse = await _client.PostAsJsonAsync("/api/v1/addresses", shipperRequest);
        var recipientResponse = await _client.PostAsJsonAsync("/api/v1/addresses", recipientRequest);

        var shipper = await shipperResponse.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions);
        var recipient = await recipientResponse.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions);

        // Create a parcel using these addresses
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
                    Description = "Electronics",
                    Quantity = 1,
                    UnitValue = 100.00m,
                    Currency = "USD",
                    Weight = 2.5m,
                    WeightUnit = WeightUnit.Lb,
                    CountryOfOrigin = "US"
                }
            }
        };

        await _client.PostAsJsonAsync("/api/v1/parcels", parcelRequest);

        // Act - Try to delete the shipper address (used by parcel)
        var deleteResponse = await _client.DeleteAsync($"/api/v1/addresses/{shipper.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, deleteResponse.StatusCode);

        var content = await deleteResponse.Content.ReadAsStringAsync();
        Assert.Contains("Cannot delete address", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Delete_RecipientAddressUsedByParcel_ReturnsConflict()
    {
        // Arrange
        var shipperRequest = new CreateAddressRequest
        {
            Street1 = "123 Sender St",
            City = "Boston",
            State = "MA",
            PostalCode = "02101",
            CountryCode = "US",
            IsResidential = false,
            ContactName = "Shipper",
            Phone = "617-555-1234",
            Email = "shipper@example.com"
        };

        var recipientRequest = new CreateAddressRequest
        {
            Street1 = "456 Receiver Ave",
            City = "Seattle",
            State = "WA",
            PostalCode = "98101",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Recipient",
            Phone = "206-555-5678",
            Email = "recipient@example.com"
        };

        var shipperResponse = await _client.PostAsJsonAsync("/api/v1/addresses", shipperRequest);
        var recipientResponse = await _client.PostAsJsonAsync("/api/v1/addresses", recipientRequest);

        var shipper = await shipperResponse.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions);
        var recipient = await recipientResponse.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions);

        // Create parcel
        var parcelRequest = new RegisterParcelRequest
        {
            ShipperAddressId = shipper!.Id,
            RecipientAddressId = recipient!.Id,
            ServiceType = ServiceType.Express,
            Description = "Test package",
            Weight = new WeightDto { Value = 1.5m, Unit = WeightUnit.Lb },
            Dimensions = new DimensionsDto { Length = 8, Width = 6, Height = 4, Unit = DimensionUnit.In },
            DeclaredValue = new DeclaredValueDto { Amount = 75.00m, Currency = "USD" },
            ContentItems = new List<ContentItemDto>
            {
                new ContentItemDto
                {
                    HsCode = "6109.10",
                    Description = "Clothing",
                    Quantity = 1,
                    UnitValue = 75.00m,
                    Currency = "USD",
                    Weight = 1.5m,
                    WeightUnit = WeightUnit.Lb,
                    CountryOfOrigin = "US"
                }
            }
        };

        await _client.PostAsJsonAsync("/api/v1/parcels", parcelRequest);

        // Act - Try to delete recipient address
        var deleteResponse = await _client.DeleteAsync($"/api/v1/addresses/{recipient.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, deleteResponse.StatusCode);

        var content = await deleteResponse.Content.ReadAsStringAsync();
        Assert.Contains("Cannot delete address", content, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("is referenced", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Delete_NonExistentAddress_ReturnsNotFound()
    {
        // Arrange
        var nonExistentId = 99999;

        // Act
        var response = await _client.DeleteAsync($"/api/v1/addresses/{nonExistentId}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("not found", content, StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region CRUD Basic Tests

    [Fact]
    public async Task Create_WithValidData_ReturnsCreated()
    {
        // Arrange
        var addressRequest = new CreateAddressRequest
        {
            Street1 = "100 Test Street",
            City = "Austin",
            State = "TX",
            PostalCode = "73301",
            CountryCode = "US",
            IsResidential = false,
            ContactName = "Test Contact",
            Phone = "512-555-1234",
            Email = "test@example.com"
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/v1/addresses", addressRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var address = await response.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions);
        Assert.NotNull(address);
        Assert.Equal("100 Test Street", address.Street1);
        Assert.Equal("Austin", address.City);
        Assert.Equal("TX", address.State);
    }

    [Fact]
    public async Task GetById_ExistingAddress_ReturnsOk()
    {
        // Arrange
        var createRequest = new CreateAddressRequest
        {
            Street1 = "200 Main St",
            City = "Portland",
            State = "OR",
            PostalCode = "97201",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Portland Resident",
            Phone = "503-555-1234",
            Email = "portland@example.com"
        };

        var createResponse = await _client.PostAsJsonAsync("/api/v1/addresses", createRequest);
        var created = await createResponse.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions);

        // Act
        var response = await _client.GetAsync($"/api/v1/addresses/{created!.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var address = await response.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions);
        Assert.NotNull(address);
        Assert.Equal(created.Id, address.Id);
        Assert.Equal("200 Main St", address.Street1);
    }

    [Fact]
    public async Task GetById_NonExistentAddress_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/v1/addresses/99999");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_ExistingAddress_ReturnsOk()
    {
        // Arrange
        var createRequest = new CreateAddressRequest
        {
            Street1 = "300 Original St",
            City = "Denver",
            State = "CO",
            PostalCode = "80201",
            CountryCode = "US",
            IsResidential = false,
            ContactName = "Original Name",
            Phone = "303-555-1234",
            Email = "original@example.com"
        };

        var createResponse = await _client.PostAsJsonAsync("/api/v1/addresses", createRequest);
        var created = await createResponse.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions);

        var updateRequest = new UpdateAddressRequest
        {
            Street1 = "300 Updated St",
            City = "Denver",
            State = "CO",
            PostalCode = "80202",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Updated Name",
            Phone = "303-555-9999",
            Email = "updated@example.com"
        };

        // Act
        var response = await _client.PutAsJsonAsync($"/api/v1/addresses/{created!.Id}", updateRequest);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await response.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal("300 Updated St", updated.Street1);
        Assert.Equal("Updated Name", updated.ContactName);
    }

    [Fact]
    public async Task GetAll_ReturnsPaginatedList()
    {
        // Arrange - Create multiple addresses
        for (int i = 0; i < 3; i++)
        {
            var addressRequest = new CreateAddressRequest
            {
                Street1 = $"{i + 1}00 Test St",
                City = "TestCity",
                State = "TX",
                PostalCode = "75000",
                CountryCode = "US",
                IsResidential = true,
                ContactName = $"Contact {i}",
                Phone = "555-555-5555",
                Email = $"test{i}@example.com"
            };

            await _client.PostAsJsonAsync("/api/v1/addresses", addressRequest);
        }

        // Act
        var response = await _client.GetAsync("/api/v1/addresses?pageSize=10");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Addresses.PagedResult<AddressResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.True(result.Items.Count >= 3);
        Assert.True(result.TotalCount >= 3);
    }

    #endregion
}




