using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;
using ParcelTracking.Application.DTOs.Analytics;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.IntegrationTests;

public class AnalyticsEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public AnalyticsEndpointsTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedClient();
    }

    [Fact]
    public async Task GetParcelCountByStatus_ReturnsAllStatusesIncludingZeros()
    {
        // Act
        var response = await _client.GetAsync("/api/v1/analytics/parcel-count-by-status");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var counts = await response.Content.ReadFromJsonAsync<List<ParcelCountByStatusDto>>(JsonOptions);
        Assert.NotNull(counts);

        // Should return all 7 parcel statuses
        Assert.Equal(7, counts.Count);

        // Verify all statuses are present
        var statusNames = counts.Select(c => c.Status.ToString()).ToList();
        Assert.Contains("LabelCreated", statusNames);
        Assert.Contains("PickedUp", statusNames);
        Assert.Contains("InTransit", statusNames);
        Assert.Contains("OutForDelivery", statusNames);
        Assert.Contains("Delivered", statusNames);
        Assert.Contains("Exception", statusNames);
        Assert.Contains("Returned", statusNames);

        // All counts should be non-negative
        Assert.All(counts, c => Assert.True(c.Count >= 0));
    }

    [Fact]
    public async Task GetParcelCountByStatus_SetsCacheControlHeader()
    {
        // Act
        var response = await _client.GetAsync("/api/v1/analytics/parcel-count-by-status");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.Public);
        Assert.Equal(60, response.Headers.CacheControl?.MaxAge?.TotalSeconds);
    }

    [Fact]
    public async Task GetDeliveryPerformance_ReturnsValidStructure()
    {
        // Act
        var response = await _client.GetAsync("/api/v1/analytics/delivery-performance");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var performance = await response.Content.ReadFromJsonAsync<DeliveryPerformanceDto>(JsonOptions);
        Assert.NotNull(performance);

        // All counts should be non-negative
        Assert.True(performance.TotalParcels >= 0);
        Assert.True(performance.Delivered >= 0);
        Assert.True(performance.InTransit >= 0);
        Assert.True(performance.Exceptions >= 0);
        Assert.True(performance.AverageDeliveryTimeHours >= 0);
        Assert.True(performance.OnTimePercentage >= 0 && performance.OnTimePercentage <= 100);
    }

    [Fact]
    public async Task GetDeliveryPerformance_WithDefaultDateRange_ReturnsCorrectDateRange()
    {
        // Act - No date parameters, should default to last 30 days
        var response = await _client.GetAsync("/api/v1/analytics/delivery-performance");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var performance = await response.Content.ReadFromJsonAsync<DeliveryPerformanceDto>(JsonOptions);
        Assert.NotNull(performance);

        // Verify date range is approximately last 30 days
        Assert.True(performance.From <= DateTimeOffset.UtcNow.AddDays(-29));
        Assert.True(performance.To >= DateTimeOffset.UtcNow.AddSeconds(-10)); // Allow small timing window
    }

    [Fact]
    public async Task GetDeliveryPerformance_WithCustomDateRange_ReturnsCorrectData()
    {
        // Arrange
        var shipper = await CreateAddressAsync();
        var recipient = await CreateAddressAsync();

        // Create parcel in a specific time window
        var createdParcel = await CreateParcelAsync(shipper.Id, recipient.Id);

        var from = DateTimeOffset.UtcNow.AddHours(-1);  // 1 hour ago
        var to = DateTimeOffset.UtcNow.AddMinutes(1);    // 1 minute from now

        // Act
        var fromParam = HttpUtility.UrlEncode(from.ToString("o"));
        var toParam = HttpUtility.UrlEncode(to.ToString("o"));
        var response = await _client.GetAsync(
            $"/api/v1/analytics/delivery-performance?from={fromParam}&to={toParam}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var performance = await response.Content.ReadFromJsonAsync<DeliveryPerformanceDto>(JsonOptions);
        Assert.NotNull(performance);

        // Should include the parcel we just created
        Assert.True(performance.TotalParcels >= 1);

        // Allow small variance in date comparison due to timing
        Assert.True((performance.From - from).TotalSeconds < 1);
        Assert.True((performance.To - to).TotalSeconds < 1);
    }

    [Fact]
    public async Task GetDeliveryPerformance_WithInvalidDateRange_Returns400()
    {
        // Arrange - from is after to
        var from = DateTimeOffset.UtcNow;
        var to = DateTimeOffset.UtcNow.AddDays(-7);

        // Act
        var fromParam = HttpUtility.UrlEncode(from.ToString("o"));
        var toParam = HttpUtility.UrlEncode(to.ToString("o"));
        var response = await _client.GetAsync(
            $"/api/v1/analytics/delivery-performance?from={fromParam}&to={toParam}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("'from' date cannot be after 'to' date", content);
    }

    [Fact]
    public async Task GetDeliveryPerformance_SetsCacheControlHeader()
    {
        // Act
        var response = await _client.GetAsync("/api/v1/analytics/delivery-performance");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.Public);
        Assert.Equal(300, response.Headers.CacheControl?.MaxAge?.TotalSeconds);
    }

    [Fact]
    public async Task GetDeliveryPerformance_DifferentDateRanges_ReturnDifferentData()
    {
        // Arrange
        var shipper = await CreateAddressAsync();
        var recipient = await CreateAddressAsync();

        // Create parcel today
        await CreateParcelAsync(shipper.Id, recipient.Id);

        var lastWeek = DateTimeOffset.UtcNow.AddDays(-7);
        var yesterday = DateTimeOffset.UtcNow.AddDays(-1);
        var today = DateTimeOffset.UtcNow;

        // Act - Query last week (should find 0)
        var fromParam1 = HttpUtility.UrlEncode(lastWeek.ToString("o"));
        var toParam1 = HttpUtility.UrlEncode(yesterday.ToString("o"));
        var response1 = await _client.GetAsync(
            $"/api/v1/analytics/delivery-performance?from={fromParam1}&to={toParam1}");
        var performance1 = await response1.Content.ReadFromJsonAsync<DeliveryPerformanceDto>(JsonOptions);

        // Act - Query including today (should find 1)
        var fromParam2 = HttpUtility.UrlEncode(yesterday.ToString("o"));
        var toParam2 = HttpUtility.UrlEncode(today.ToString("o"));
        var response2 = await _client.GetAsync(
            $"/api/v1/analytics/delivery-performance?from={fromParam2}&to={toParam2}");
        var performance2 = await response2.Content.ReadFromJsonAsync<DeliveryPerformanceDto>(JsonOptions);

        // Assert
        Assert.NotNull(performance1);
        Assert.NotNull(performance2);
        Assert.Equal(0, performance1.TotalParcels);
        Assert.Equal(1, performance2.TotalParcels);
    }

    [Fact]
    public async Task GetExceptionReasons_ReturnsAggregatedReasons()
    {
        // Act
        var response = await _client.GetAsync("/api/v1/analytics/exception-reasons");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var reasons = await response.Content.ReadFromJsonAsync<List<ExceptionReasonDto>>(JsonOptions);
        Assert.NotNull(reasons);

        // Each reason should have valid data
        foreach (var reason in reasons)
        {
            Assert.NotEmpty(reason.Reason);
            Assert.True(reason.Count > 0);
            Assert.True(reason.Percentage > 0 && reason.Percentage <= 100);
        }

        // All percentages should sum to approximately 100
        if (reasons.Count > 0)
        {
            var totalPercentage = reasons.Sum(r => r.Percentage);
            Assert.InRange(totalPercentage, 99.0, 101.0); // Allow small rounding variance
        }
    }

    [Fact]
    public async Task GetExceptionReasons_WithInvalidDateRange_Returns400()
    {
        // Arrange - from is after to
        var from = DateTimeOffset.UtcNow;
        var to = DateTimeOffset.UtcNow.AddDays(-7);

        // Act
        var fromParam = HttpUtility.UrlEncode(from.ToString("o"));
        var toParam = HttpUtility.UrlEncode(to.ToString("o"));
        var response = await _client.GetAsync(
            $"/api/v1/analytics/exception-reasons?from={fromParam}&to={toParam}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("'from' date cannot be after 'to' date", content);
    }

    [Fact]
    public async Task GetExceptionReasons_SetsCacheControlHeader()
    {
        // Act
        var response = await _client.GetAsync("/api/v1/analytics/exception-reasons");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.Public);
        Assert.Equal(300, response.Headers.CacheControl?.MaxAge?.TotalSeconds);
    }

    [Fact]
    public async Task GetServiceBreakdown_ReturnsServiceStatistics()
    {
        // Act
        var response = await _client.GetAsync("/api/v1/analytics/service-breakdown");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var breakdown = await response.Content.ReadFromJsonAsync<List<ServiceBreakdownDto>>(JsonOptions);
        Assert.NotNull(breakdown);

        // Each service type should have valid data
        foreach (var service in breakdown)
        {
            Assert.NotEmpty(service.ServiceType);
            Assert.True(service.Count > 0);
            Assert.True(service.AverageDeliveryTimeHours >= 0);
        }
    }

    [Fact]
    public async Task GetServiceBreakdown_WithInvalidDateRange_Returns400()
    {
        // Arrange - from is after to
        var from = DateTimeOffset.UtcNow;
        var to = DateTimeOffset.UtcNow.AddDays(-7);

        // Act
        var fromParam = HttpUtility.UrlEncode(from.ToString("o"));
        var toParam = HttpUtility.UrlEncode(to.ToString("o"));
        var response = await _client.GetAsync(
            $"/api/v1/analytics/service-breakdown?from={fromParam}&to={toParam}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("'from' date cannot be after 'to' date", content);
    }

    [Fact]
    public async Task GetServiceBreakdown_SetsCacheControlHeader()
    {
        // Act
        var response = await _client.GetAsync("/api/v1/analytics/service-breakdown");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.Public);
        Assert.Equal(300, response.Headers.CacheControl?.MaxAge?.TotalSeconds);
    }

    // Helper methods
    private async Task<AddressResponse> CreateAddressAsync()
    {
        var address = new
        {
            Street1 = "123 Test St",
            City = "Test City",
            State = "TS",
            PostalCode = "12345",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Test Contact",
            Phone = "555-1234"
        };

        var response = await _client.PostAsJsonAsync("/api/v1/addresses", address);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AddressResponse>(JsonOptions))!;
    }

    private async Task<ParcelResponse> CreateParcelAsync(int shipperAddressId, int recipientAddressId)
    {
        var request = new
        {
            ShipperAddressId = shipperAddressId,
            RecipientAddressId = recipientAddressId,
            ServiceType = "Standard",
            Description = "Test parcel",
            Weight = new { Value = 2.5, Unit = "Kg" },
            Dimensions = new { Length = 10, Width = 10, Height = 10, Unit = "Cm" },
            DeclaredValue = new { Amount = 100.00, Currency = "USD" },
            ContentItems = new[]
            {
                new
                {
                    HsCode = "8471.30",
                    Description = "Test item",
                    Quantity = 1,
                    UnitValue = 100.00,
                    Currency = "USD",
                    Weight = 2.5,
                    WeightUnit = "Kg",
                    CountryOfOrigin = "US"
                }
            }
        };

        var response = await _client.PostAsJsonAsync("/api/v1/parcels", request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ParcelResponse>(JsonOptions))!;
    }

    private async Task UpdateParcelStatusAsync(int parcelId, ParcelStatus status)
    {
        var patchDoc = $@"[
            {{
                ""op"": ""replace"",
                ""path"": ""/status"",
                ""value"": ""{status}""
            }}
        ]";

        var response = await _client.PatchAsync(
            $"/api/v1/parcels/{parcelId}",
            new StringContent(patchDoc, System.Text.Encoding.UTF8, "application/json-patch+json"));

        response.EnsureSuccessStatusCode();
    }

    private async Task MarkAsDeliveredAsync(int parcelId)
    {
        // Get the parcel to find its tracking number
        var getResponse = await _client.GetAsync($"/api/v1/parcels/{parcelId}");
        var parcel = await getResponse.Content.ReadFromJsonAsync<ParcelResponse>(JsonOptions);

        // Create delivery confirmation
        var confirmation = new
        {
            ReceivedBy = "Test Recipient",
            DeliveryLocation = "Front door",
            DeliveredAt = DateTimeOffset.UtcNow
        };

        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcel!.TrackingNumber}/delivery-confirmation", confirmation);
    }

    private class AddressResponse
    {
        public int Id { get; set; }
    }

    private class ParcelResponse
    {
        public int Id { get; set; }
        public string TrackingNumber { get; set; } = string.Empty;
    }
}
