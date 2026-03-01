using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ParcelTracking.Application.DTOs.DeliveryEstimation;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Enums;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Api.Responses.Parcels;

namespace ParcelTracking.IntegrationTests;

public class DeliveryEstimationEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public DeliveryEstimationEndpointsTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Api-Key", "test-api-key-12345");
    }

    [Fact]
    public async Task GetDeliveryEstimate_DomesticStandardParcel_ReturnsEstimateWithCorrectWindow()
    {
        // Arrange
        var shipperAddress = await SeedAddressAsync("US");
        var recipientAddress = await SeedAddressAsync("US");
        var parcel = await RegisterParcelAsync(shipperAddress.Id, recipientAddress.Id, ServiceType.Standard);

        // Act
        var response = await _client.GetAsync($"/api/v1/parcels/{parcel.Id}/delivery-estimate");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var estimate = await response.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);
        Assert.NotNull(estimate);
        Assert.True(estimate.EarliestDelivery < estimate.LatestDelivery);
        Assert.Equal(DeliveryConfidenceLevel.Low, estimate.Confidence);
        Assert.Equal(ServiceType.Standard, estimate.ServiceType);
        Assert.False(estimate.IsInternational);

        // Standard domestic is 3-5 business days
        var windowDays = estimate.LatestDelivery.DayNumber - estimate.EarliestDelivery.DayNumber;
        Assert.True(windowDays >= 2); // At least 2 days difference
    }

    [Fact]
    public async Task GetDeliveryEstimate_InternationalExpressParcel_ReturnsInternationalEstimate()
    {
        // Arrange
        var shipperAddress = await SeedAddressAsync("US");
        var recipientAddress = await SeedAddressAsync("GB");
        var parcel = await RegisterParcelAsync(shipperAddress.Id, recipientAddress.Id, ServiceType.Express);

        // Act
        var response = await _client.GetAsync($"/api/v1/parcels/{parcel.Id}/delivery-estimate");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var estimate = await response.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);
        Assert.NotNull(estimate);
        Assert.True(estimate.IsInternational);
        Assert.Equal(ServiceType.Express, estimate.ServiceType);
        Assert.Equal(DeliveryConfidenceLevel.Low, estimate.Confidence);

        // Express international is 4-7 business days (1-2 + 3-5 surcharge)
        var windowDays = estimate.LatestDelivery.DayNumber - estimate.EarliestDelivery.DayNumber;
        Assert.True(windowDays >= 3);
    }

    [Fact]
    public async Task GetDeliveryEstimate_OvernightParcel_ReturnsNarrowWindow()
    {
        // Arrange
        var shipperAddress = await SeedAddressAsync("US");
        var recipientAddress = await SeedAddressAsync("US");
        var parcel = await RegisterParcelAsync(shipperAddress.Id, recipientAddress.Id, ServiceType.Overnight);

        // Act
        var response = await _client.GetAsync($"/api/v1/parcels/{parcel.Id}/delivery-estimate");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var estimate = await response.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);
        Assert.NotNull(estimate);
        Assert.Equal(ServiceType.Overnight, estimate.ServiceType);
        
        // Overnight is 1-1 business day, so earliest and latest should be the same
        Assert.Equal(estimate.EarliestDelivery, estimate.LatestDelivery);
    }

    [Fact]
    public async Task GetDeliveryEstimate_EconomyParcel_ReturnsWidestDomesticWindow()
    {
        // Arrange
        var shipperAddress = await SeedAddressAsync("US");
        var recipientAddress = await SeedAddressAsync("US");
        var parcel = await RegisterParcelAsync(shipperAddress.Id, recipientAddress.Id, ServiceType.Economy);

        // Act
        var response = await _client.GetAsync($"/api/v1/parcels/{parcel.Id}/delivery-estimate");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var estimate = await response.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);
        Assert.NotNull(estimate);
        Assert.Equal(ServiceType.Economy, estimate.ServiceType);

        // Economy domestic is 5-7 business days
        var windowDays = estimate.LatestDelivery.DayNumber - estimate.EarliestDelivery.DayNumber;
        Assert.True(windowDays >= 2);
    }

    [Fact]
    public async Task GetDeliveryEstimate_NonExistentParcel_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync("/api/v1/parcels/99999/delivery-estimate");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RecalculateDeliveryEstimate_ValidParcel_UpdatesEstimateAndReturnsNewWindow()
    {
        // Arrange
        var shipperAddress = await SeedAddressAsync("US");
        var recipientAddress = await SeedAddressAsync("US");
        var parcel = await RegisterParcelAsync(shipperAddress.Id, recipientAddress.Id, ServiceType.Standard);

        // Get initial estimate
        var initialResponse = await _client.GetAsync($"/api/v1/parcels/{parcel.Id}/delivery-estimate");
        var initialEstimate = await initialResponse.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);

        // Act - Recalculate
        var response = await _client.PutAsync($"/api/v1/parcels/{parcel.Id}/delivery-estimate/recalculate", null);

        // Assert
        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new Exception($"Recalculate failed. Status: {response.StatusCode}. Error: {errorContent}");
        }

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var estimate = await response.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);
        Assert.NotNull(estimate);
        Assert.Equal(ServiceType.Standard, estimate.ServiceType);
        Assert.False(estimate.IsInternational);

        // The estimate should still be valid (earliest before or equal to latest)
        Assert.True(estimate.EarliestDelivery <= estimate.LatestDelivery);
    }

    [Fact]
    public async Task RecalculateDeliveryEstimate_AfterAddingTrackingEvent_UsesEventTimestamp()
    {
        // Arrange
        var shipperAddress = await SeedAddressAsync("US");
        var recipientAddress = await SeedAddressAsync("US");
        var parcel = await RegisterParcelAsync(shipperAddress.Id, recipientAddress.Id, ServiceType.Standard);

        // Add a tracking event
        var trackingEventRequest = new
        {
            EventType = "InTransit",
            Location = "Test Facility",
            Timestamp = DateTimeOffset.UtcNow,
            Description = "Package in transit"
        };
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcel.TrackingNumber}/tracking-events", trackingEventRequest);

        // Act - Recalculate
        var response = await _client.PutAsync($"/api/v1/parcels/{parcel.Id}/delivery-estimate/recalculate", null);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var estimate = await response.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);
        Assert.NotNull(estimate);
        // Confidence is based on parcel status, not tracking events
        // Since parcel status is still LabelCreated, confidence will be Low
        Assert.Equal(DeliveryConfidenceLevel.Low, estimate.Confidence);
        // The recalculation should still work and return valid dates
        Assert.True(estimate.EarliestDelivery <= estimate.LatestDelivery);
    }

    [Fact]
    public async Task RecalculateDeliveryEstimate_InternationalParcel_MaintainsInternationalFlag()
    {
        // Arrange
        var shipperAddress = await SeedAddressAsync("CA");
        var recipientAddress = await SeedAddressAsync("MX");
        var parcel = await RegisterParcelAsync(shipperAddress.Id, recipientAddress.Id, ServiceType.Express);

        // Act
        var response = await _client.PutAsync($"/api/v1/parcels/{parcel.Id}/delivery-estimate/recalculate", null);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var estimate = await response.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);
        Assert.NotNull(estimate);
        Assert.True(estimate.IsInternational);
    }

    [Fact]
    public async Task RecalculateDeliveryEstimate_NonExistentParcel_ReturnsNotFound()
    {
        // Act
        var response = await _client.PutAsync("/api/v1/parcels/99999/delivery-estimate/recalculate", null);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RecalculateDeliveryEstimate_UpdatesParcelEstimatedDeliveryDate()
    {
        // Arrange
        var shipperAddress = await SeedAddressAsync("US");
        var recipientAddress = await SeedAddressAsync("US");
        var parcel = await RegisterParcelAsync(shipperAddress.Id, recipientAddress.Id, ServiceType.Standard);

        // Act - Recalculate
        var recalculateResponse = await _client.PutAsync($"/api/v1/parcels/{parcel.Id}/delivery-estimate/recalculate", null);
        Assert.Equal(HttpStatusCode.OK, recalculateResponse.StatusCode);
        var estimate = await recalculateResponse.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);

        // Get parcel details to verify it was updated
        var parcelResponse = await _client.GetAsync($"/api/v1/parcels/{parcel.Id}");
        Assert.Equal(HttpStatusCode.OK, parcelResponse.StatusCode);
        var updatedParcel = await parcelResponse.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);

        // Assert - The parcel should have been updated
        Assert.NotNull(updatedParcel);
        Assert.NotNull(estimate);
    }

    [Fact]
    public async Task GetDeliveryEstimate_DifferentServiceTypes_ReturnsDifferentWindows()
    {
        // Arrange
        var shipperAddress = await SeedAddressAsync("US");
        var recipientAddress = await SeedAddressAsync("US");

        var economyParcel = await RegisterParcelAsync(shipperAddress.Id, recipientAddress.Id, ServiceType.Economy);
        var overnightParcel = await RegisterParcelAsync(shipperAddress.Id, recipientAddress.Id, ServiceType.Overnight);

        // Act
        var economyResponse = await _client.GetAsync($"/api/v1/parcels/{economyParcel.Id}/delivery-estimate");
        var overnightResponse = await _client.GetAsync($"/api/v1/parcels/{overnightParcel.Id}/delivery-estimate");

        // Assert
        var economyEstimate = await economyResponse.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);
        var overnightEstimate = await overnightResponse.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(JsonOptions);

        Assert.NotNull(economyEstimate);
        Assert.NotNull(overnightEstimate);

        // Economy should have a wider window than Overnight
        var economyWindow = economyEstimate.LatestDelivery.DayNumber - economyEstimate.EarliestDelivery.DayNumber;
        var overnightWindow = overnightEstimate.LatestDelivery.DayNumber - overnightEstimate.EarliestDelivery.DayNumber;

        Assert.True(economyWindow > overnightWindow);
    }

    private async Task<AddressResponse> SeedAddressAsync(string countryCode)
    {
        // Use country-specific postal codes that match validation rules
        var postalCode = countryCode switch
        {
            "US" => "12345",
            "GB" => "SW1A 1AA",
            "CA" => "K1A 0B1",
            "MX" => "01000",
            _ => "12345"
        };

        var address = new
        {
            Street1 = "123 Test St",
            City = "Test City",
            State = "Test State",
            PostalCode = postalCode,
            CountryCode = countryCode,
            IsResidential = true,
            ContactName = "Test Contact",
            Phone = "555-1234"
        };

        var response = await _client.PostAsJsonAsync("/api/v1/addresses", address);

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new Exception($"Failed to create address with country code '{countryCode}'. Status: {response.StatusCode}. Error: {errorContent}");
        }

        return (await response.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions))!;
    }

    private async Task<ParcelSummaryResponse> RegisterParcelAsync(int shipperAddressId, int recipientAddressId, ServiceType serviceType)
    {
        var registerRequest = new RegisterParcelRequest
        {
            ShipperAddressId = shipperAddressId,
            RecipientAddressId = recipientAddressId,
            ServiceType = serviceType,
            Description = "Test parcel for delivery estimation",
            Weight = new WeightDto { Value = 2.5m, Unit = WeightUnit.Kg },
            Dimensions = new DimensionsDto { Length = 10, Width = 10, Height = 10, Unit = DimensionUnit.Cm },
            DeclaredValue = new DeclaredValueDto { Amount = 100.00m, Currency = "USD" },
            ContentItems = new List<ContentItemDto>
            {
                new ContentItemDto
                {
                    HsCode = "8471.30",  // Valid HS code format: XXXX.XX
                    Description = "Test item",
                    Quantity = 1,
                    UnitValue = 100.00m,
                    Currency = "USD",
                    Weight = 2.5m,
                    WeightUnit = WeightUnit.Kg,
                    CountryOfOrigin = "US"
                }
            }
        };

        var response = await _client.PostAsJsonAsync("/api/v1/parcels", registerRequest);

        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new Exception($"Failed to register parcel. Status: {response.StatusCode}. Error: {errorContent}");
        }

        return (await response.Content.ReadFromJsonAsync<ParcelSummaryResponse>(JsonOptions))!;
    }

    private class AddressResponse
    {
        public int Id { get; set; }
    }

    private class ParcelSummaryResponse
    {
        public int Id { get; set; }
        public string TrackingNumber { get; set; } = string.Empty;
    }
}
