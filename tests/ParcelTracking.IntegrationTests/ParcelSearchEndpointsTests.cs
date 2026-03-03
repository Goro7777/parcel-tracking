using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Api.Responses.Parcels;

namespace ParcelTracking.IntegrationTests;

public class ParcelSearchEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ParcelSearchEndpointsTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedClient();
    }

    #region Filter Tests

    [Fact]
    public async Task Search_WithStatusFilter_ReturnsOnlyMatchingParcels()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Standard, "Standard parcel", ParcelStatus.InTransit);
        await CreateParcelAsync(ServiceType.Express, "Express parcel", ParcelStatus.Delivered);
        await CreateParcelAsync(ServiceType.Overnight, "Overnight parcel", ParcelStatus.InTransit);

        // Act
        var response = await _client.GetAsync("/api/v1/parcels?status=InTransit");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.True(result.Items.Count >= 2);
        Assert.All(result.Items, p => Assert.Equal(ParcelStatus.InTransit, p.Status));
    }

    [Fact]
    public async Task Search_WithServiceTypeFilter_ReturnsOnlyMatchingParcels()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Standard, "Standard 1", ParcelStatus.LabelCreated);
        await CreateParcelAsync(ServiceType.Express, "Express 1", ParcelStatus.LabelCreated);
        await CreateParcelAsync(ServiceType.Standard, "Standard 2", ParcelStatus.LabelCreated);

        // Act
        var response = await _client.GetAsync("/api/v1/parcels?serviceType=Standard");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.True(result.Items.Count >= 2);
        Assert.All(result.Items, p => Assert.Equal(ServiceType.Standard, p.ServiceType));
    }

    [Fact]
    public async Task Search_WithMultipleFilters_ReturnsMatchingParcels()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Express, "Express InTransit", ParcelStatus.InTransit);
        await CreateParcelAsync(ServiceType.Express, "Express Delivered", ParcelStatus.Delivered);
        await CreateParcelAsync(ServiceType.Standard, "Standard InTransit", ParcelStatus.InTransit);

        // Act - Filter by both service type AND status
        var response = await _client.GetAsync("/api/v1/parcels?serviceType=Express&status=InTransit");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.True(result.Items.Count >= 1);
        Assert.All(result.Items, p =>
        {
            Assert.Equal(ServiceType.Express, p.ServiceType);
            Assert.Equal(ParcelStatus.InTransit, p.Status);
        });
    }

    [Fact]
    public async Task Search_WithKeyword_ReturnsMatchingParcels()
    {
        // Arrange
        var trackingNumber = await CreateParcelAsync(ServiceType.Standard, "Laptop computer", ParcelStatus.LabelCreated);

        // Act - Search by tracking number substring
        var response = await _client.GetAsync($"/api/v1/parcels?keyword={trackingNumber.Substring(0, 8)}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.Contains(result.Items, p => p.TrackingNumber == trackingNumber);
    }

    [Fact]
    public async Task Search_WithKeywordInDescription_ReturnsMatchingParcels()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Standard, "Laptop computer", ParcelStatus.LabelCreated);
        await CreateParcelAsync(ServiceType.Express, "Phone accessories", ParcelStatus.LabelCreated);

        // Act
        var response = await _client.GetAsync("/api/v1/parcels?keyword=laptop");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.Contains(result.Items, p => p.Description.Contains("Laptop", StringComparison.OrdinalIgnoreCase));
    }

    #endregion

    #region Sorting Tests

    [Fact]
    public async Task Search_SortByCreatedAt_Ascending_ReturnsSortedResults()
    {
        // Arrange - Create parcels with delays to ensure different timestamps
        await CreateParcelAsync(ServiceType.Standard, "First", ParcelStatus.LabelCreated);
        await Task.Delay(100);
        await CreateParcelAsync(ServiceType.Express, "Second", ParcelStatus.LabelCreated);
        await Task.Delay(100);
        await CreateParcelAsync(ServiceType.Overnight, "Third", ParcelStatus.LabelCreated);

        // Act
        var response = await _client.GetAsync("/api/v1/parcels?sortBy=createdAt&sortDescending=false");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.True(result.Items.Count >= 3);

        // Verify ascending order
        for (int i = 0; i < result.Items.Count - 1; i++)
        {
            Assert.True(result.Items[i].CreatedAt <= result.Items[i + 1].CreatedAt,
                "Parcels should be sorted by CreatedAt ascending");
        }
    }

    [Fact]
    public async Task Search_SortByCreatedAt_Descending_ReturnsSortedResults()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Standard, "Parcel 1", ParcelStatus.LabelCreated);
        await Task.Delay(100);
        await CreateParcelAsync(ServiceType.Express, "Parcel 2", ParcelStatus.LabelCreated);

        // Act
        var response = await _client.GetAsync("/api/v1/parcels?sortBy=createdAt&sortDescending=true");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);

        // Verify descending order (newest first)
        for (int i = 0; i < result.Items.Count - 1; i++)
        {
            Assert.True(result.Items[i].CreatedAt >= result.Items[i + 1].CreatedAt,
                "Parcels should be sorted by CreatedAt descending");
        }
    }

    [Fact]
    public async Task Search_SortByStatus_ReturnsSortedResults()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Standard, "Delivered", ParcelStatus.Delivered);
        await CreateParcelAsync(ServiceType.Express, "InTransit", ParcelStatus.InTransit);
        await CreateParcelAsync(ServiceType.Overnight, "PickedUp", ParcelStatus.PickedUp);

        // Act
        var response = await _client.GetAsync("/api/v1/parcels?sortBy=status&sortDescending=false");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        
        // Verify sorting (enum values are sorted)
        for (int i = 0; i < result.Items.Count - 1; i++)
        {
            Assert.True(result.Items[i].Status <= result.Items[i + 1].Status,
                "Parcels should be sorted by Status");
        }
    }

    #endregion

    #region Pagination Tests

    [Fact]
    public async Task Search_WithPageSize_ReturnsLimitedResults()
    {
        // Arrange - Create 5 parcels
        for (int i = 0; i < 5; i++)
        {
            await CreateParcelAsync(ServiceType.Standard, $"Parcel {i}", ParcelStatus.LabelCreated);
        }

        // Act - Request page size of 2
        var response = await _client.GetAsync("/api/v1/parcels?pageSize=2");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.Equal(2, result.Items.Count);
        Assert.Equal(2, result.PageSize);
    }

    [Fact]
    public async Task Search_WithCursorPagination_ReturnsNextPage()
    {
        // Arrange - Create 3 parcels
        await CreateParcelAsync(ServiceType.Standard, "Parcel 1", ParcelStatus.LabelCreated);
        await Task.Delay(100);
        await CreateParcelAsync(ServiceType.Express, "Parcel 2", ParcelStatus.LabelCreated);
        await Task.Delay(100);
        await CreateParcelAsync(ServiceType.Overnight, "Parcel 3", ParcelStatus.LabelCreated);

        // Act - Get first page
        var firstPageResponse = await _client.GetAsync("/api/v1/parcels?pageSize=2&sortBy=createdAt");
        var firstPage = await firstPageResponse.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);

        Assert.NotNull(firstPage);
        Assert.NotNull(firstPage.NextCursor);
        Assert.True(firstPage.HasNextPage);

        // Get second page using cursor
        var secondPageResponse = await _client.GetAsync(
            $"/api/v1/parcels?pageSize=2&sortBy=createdAt&cursor={firstPage.NextCursor}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, secondPageResponse.StatusCode);

        var secondPage = await secondPageResponse.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(secondPage);
        
        // Second page should have different items
        Assert.DoesNotContain(secondPage.Items, p => 
            firstPage.Items.Any(fp => fp.Id == p.Id));
    }

    [Fact]
    public async Task Search_ExceedsMaxPageSize_ClampedTo100()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Standard, "Test", ParcelStatus.LabelCreated);

        // Act - Request excessive page size
        var response = await _client.GetAsync("/api/v1/parcels?pageSize=500");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        
        // PageSize should be clamped to 100
        Assert.True(result.PageSize <= 100);
    }

    #endregion

    #region Cache Tests

    [Fact]
    public async Task Search_ReturnsCacheControlHeader()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Standard, "Test", ParcelStatus.LabelCreated);

        // Act
        var response = await _client.GetAsync("/api/v1/parcels");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify Cache-Control header is present (30 seconds)
        Assert.NotNull(response.Headers.CacheControl);
        Assert.True(response.Headers.CacheControl.MaxAge.HasValue);
        Assert.Equal(30, response.Headers.CacheControl.MaxAge.Value.TotalSeconds);
    }

    [Fact]
    public async Task Search_VariesByQueryParameters()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Standard, "Standard", ParcelStatus.InTransit);
        await CreateParcelAsync(ServiceType.Express, "Express", ParcelStatus.Delivered);

        // Act - Two different queries
        var response1 = await _client.GetAsync("/api/v1/parcels?status=InTransit");
        var response2 = await _client.GetAsync("/api/v1/parcels?status=Delivered");

        // Assert - Both should succeed and return different results
        Assert.Equal(HttpStatusCode.OK, response1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, response2.StatusCode);

        var result1 = await response1.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        var result2 = await response2.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);

        Assert.NotNull(result1);
        Assert.NotNull(result2);

        // Different filters should return different results
        Assert.All(result1.Items, p => Assert.Equal(ParcelStatus.InTransit, p.Status));
        Assert.All(result2.Items, p => Assert.Equal(ParcelStatus.Delivered, p.Status));
    }

    #endregion

    #region Date Range Tests

    [Fact]
    public async Task Search_WithoutDateFilter_ReturnsAllParcels()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Standard, "Parcel 1", ParcelStatus.LabelCreated);
        await CreateParcelAsync(ServiceType.Express, "Parcel 2", ParcelStatus.LabelCreated);

        // Act - Search without date filter
        var response = await _client.GetAsync("/api/v1/parcels");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.True(result.Items.Count >= 2);
    }

    #endregion

    #region City and Country Filter Tests

    [Fact]
    public async Task Search_WithCityFilter_ReturnsMatchingParcels()
    {
        // Arrange
        var nyTracking = await CreateParcelWithCitiesAsync("New York", "Chicago");
        var laTracking = await CreateParcelWithCitiesAsync("Los Angeles", "Miami");

        // Act
        var response = await _client.GetAsync("/api/v1/parcels?city=Chicago");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);

        // Should find parcel with Chicago as recipient city
        Assert.Contains(result.Items, p => p.TrackingNumber == nyTracking);
    }

    #endregion

    #region Edge Cases

    [Fact]
    public async Task Search_WithNoResults_ReturnsEmptyList()
    {
        // Act - Search for non-existent status combination
        var response = await _client.GetAsync("/api/v1/parcels?status=Returned");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
    }

    [Fact]
    public async Task Search_WithoutFilters_ReturnsAllParcels()
    {
        // Arrange
        await CreateParcelAsync(ServiceType.Standard, "Parcel 1", ParcelStatus.LabelCreated);
        await CreateParcelAsync(ServiceType.Express, "Parcel 2", ParcelStatus.InTransit);

        // Act
        var response = await _client.GetAsync("/api/v1/parcels");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<ParcelTracking.Application.DTOs.Parcels.PagedResult<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(result);
        Assert.True(result.Items.Count >= 2);
        Assert.True(result.TotalCount >= 2);
    }

    #endregion

    #region Helper Methods

    private async Task<string> CreateParcelAsync(
        ServiceType serviceType,
        string description,
        ParcelStatus targetStatus)
    {
        // Create addresses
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

        var shipper = await shipperResponse.Content.ReadFromJsonAsync<AddressDto>(JsonOptions);
        var recipient = await recipientResponse.Content.ReadFromJsonAsync<AddressDto>(JsonOptions);

        // Create parcel
        var parcelRequest = new RegisterParcelRequest
        {
            ShipperAddressId = shipper!.Id,
            RecipientAddressId = recipient!.Id,
            ServiceType = serviceType,
            Description = description,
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

        var parcelResponse = await _client.PostAsJsonAsync("/api/v1/parcels", parcelRequest);
        var parcel = await parcelResponse.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);

        // Transition to target status if needed
        if (targetStatus != ParcelStatus.LabelCreated)
        {
            var transitionPath = GetTransitionPath(ParcelStatus.LabelCreated, targetStatus);

            foreach (var status in transitionPath)
            {
                var patchDoc = $@"[{{""op"":""replace"",""path"":""/status"",""value"":""{status}""}}]";
                await _client.PatchAsync(
                    $"/api/v1/parcels/{parcel!.Id}",
                    new StringContent(patchDoc, System.Text.Encoding.UTF8, "application/json-patch+json"));
            }
        }

        return parcel!.TrackingNumber;
    }

    private async Task<string> CreateParcelWithCitiesAsync(string shipperCity, string recipientCity)
    {
        // Create addresses with specific cities
        var shipperRequest = new CreateAddressRequest
        {
            Street1 = "123 Sender St",
            City = shipperCity,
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
            City = recipientCity,
            State = "IL",
            PostalCode = "60601",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Jane Smith",
            Phone = "312-555-5678",
            Email = "jane@example.com"
        };

        var shipperResponse = await _client.PostAsJsonAsync("/api/v1/addresses", shipperRequest);
        var recipientResponse = await _client.PostAsJsonAsync("/api/v1/addresses", recipientRequest);

        var shipper = await shipperResponse.Content.ReadFromJsonAsync<AddressDto>(JsonOptions);
        var recipient = await recipientResponse.Content.ReadFromJsonAsync<AddressDto>(JsonOptions);

        // Create parcel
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

        var parcelResponse = await _client.PostAsJsonAsync("/api/v1/parcels", parcelRequest);
        var parcel = await parcelResponse.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);

        return parcel!.TrackingNumber;
    }

    private static List<ParcelStatus> GetTransitionPath(ParcelStatus from, ParcelStatus to)
    {
        var deliveryPath = new List<ParcelStatus>
        {
            ParcelStatus.LabelCreated,
            ParcelStatus.PickedUp,
            ParcelStatus.InTransit,
            ParcelStatus.OutForDelivery,
            ParcelStatus.Delivered
        };

        var fromIndex = deliveryPath.IndexOf(from);
        var toIndex = deliveryPath.IndexOf(to);

        if (fromIndex == -1 || toIndex == -1 || toIndex <= fromIndex)
            return new List<ParcelStatus>();

        return deliveryPath.Skip(fromIndex + 1).Take(toIndex - fromIndex).ToList();
    }

    #endregion
}


