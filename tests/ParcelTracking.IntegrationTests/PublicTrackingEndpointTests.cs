using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.DeliveryConfirmations;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Api.Responses.Parcels;

namespace ParcelTracking.IntegrationTests;

public class PublicTrackingEndpointTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _authenticatedClient;
    private readonly HttpClient _unauthenticatedClient;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public PublicTrackingEndpointTests(CustomWebApplicationFactory factory)
    {
        _authenticatedClient = factory.CreateAuthenticatedClient();
        _unauthenticatedClient = factory.CreateClient(); // No API key
    }

    #region Unauthenticated Access Tests

    [Fact]
    public async Task GetByTrackingNumber_WithoutAuthentication_ReturnsOk()
    {
        // Arrange
        var trackingNumber = await CreateParcelAsync();

        // Act - Use unauthenticated client
        var response = await _unauthenticatedClient.GetAsync(
            $"/api/v1/tracking/{trackingNumber}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tracking = await response.Content.ReadFromJsonAsync<TrackingResponse>(JsonOptions);
        Assert.NotNull(tracking);
        Assert.Equal(trackingNumber, tracking.TrackingNumber);
    }

    [Fact]
    public async Task GetByTrackingNumber_WithAuthentication_AlsoWorks()
    {
        // Arrange
        var trackingNumber = await CreateParcelAsync();

        // Act - Use authenticated client (should also work)
        var response = await _authenticatedClient.GetAsync(
            $"/api/v1/tracking/{trackingNumber}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    #endregion

    #region Response Content Tests

    [Fact]
    public async Task GetByTrackingNumber_ReturnsLimitedAddressInfo()
    {
        // Arrange
        var trackingNumber = await CreateParcelAsync();

        // Act
        var response = await _unauthenticatedClient.GetAsync(
            $"/api/v1/tracking/{trackingNumber}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tracking = await response.Content.ReadFromJsonAsync<TrackingResponse>(JsonOptions);
        Assert.NotNull(tracking);
        
        // Should include city and state only (privacy)
        Assert.Equal("Los Angeles", tracking.RecipientCity);
        Assert.Equal("CA", tracking.RecipientState);
        
        // Should NOT include full address details (verify by checking response type)
        var content = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Street1", content);
        Assert.DoesNotContain("PostalCode", content);
    }

    [Fact]
    public async Task GetByTrackingNumber_ForInTransitParcel_ReturnsCorrectStatus()
    {
        // Arrange
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        // Act
        var response = await _unauthenticatedClient.GetAsync(
            $"/api/v1/tracking/{trackingNumber}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tracking = await response.Content.ReadFromJsonAsync<TrackingResponse>(JsonOptions);
        Assert.NotNull(tracking);
        Assert.Equal(ParcelStatus.InTransit, tracking.Status);
        Assert.False(tracking.IsDelivered);
        Assert.Null(tracking.DeliveredAt);
    }

    [Fact]
    public async Task GetByTrackingNumber_ForDeliveredParcel_IncludesDeliveryInfo()
    {
        // Arrange - Properly deliver a parcel via delivery confirmation
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        // Create delivery confirmation to properly set ActualDeliveryDate
        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "Front door",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        await _authenticatedClient.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Act
        var response = await _unauthenticatedClient.GetAsync(
            $"/api/v1/tracking/{trackingNumber}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tracking = await response.Content.ReadFromJsonAsync<TrackingResponse>(JsonOptions);
        Assert.NotNull(tracking);
        Assert.Equal(ParcelStatus.Delivered, tracking.Status);
        Assert.True(tracking.IsDelivered);
        Assert.NotNull(tracking.DeliveredAt);
        Assert.True(tracking.DaysInTransit >= 0);
    }

    [Fact]
    public async Task GetByTrackingNumber_WithNonExistentTracking_ReturnsNotFound()
    {
        // Act
        var response = await _unauthenticatedClient.GetAsync(
            "/api/v1/tracking/PKT-NONEXISTENT");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("not found", content, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("PKT-NONEXISTENT", content);
    }

    #endregion

    #region Caching Tests

    [Fact]
    public async Task GetByTrackingNumber_ReturnsCacheControlHeader()
    {
        // Arrange
        var trackingNumber = await CreateParcelAsync();

        // Act
        var response = await _unauthenticatedClient.GetAsync(
            $"/api/v1/tracking/{trackingNumber}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Verify Cache-Control header is present (RealTime profile = 60 seconds)
        Assert.True(response.Headers.CacheControl != null, 
            "Response should include Cache-Control header");
        Assert.True(response.Headers.CacheControl!.MaxAge.HasValue,
            "Cache-Control should specify max-age");
        Assert.Equal(60, response.Headers.CacheControl.MaxAge!.Value.TotalSeconds);
    }

    [Fact]
    public async Task GetByTrackingNumber_CacheIsPublic()
    {
        // Arrange
        var trackingNumber = await CreateParcelAsync();

        // Act
        var response = await _unauthenticatedClient.GetAsync(
            $"/api/v1/tracking/{trackingNumber}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.Public,
            "Public tracking endpoint should have public cache (Location=Any)");
    }

    #endregion

    #region Helper Methods

    private async Task<string> CreateParcelAsync()
    {
        return await CreateParcelInStatusAsync(ParcelStatus.LabelCreated);
    }

    private async Task<string> CreateParcelInStatusAsync(ParcelStatus status)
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

        var shipperResponse = await _authenticatedClient.PostAsJsonAsync("/api/v1/addresses", shipperRequest);
        var recipientResponse = await _authenticatedClient.PostAsJsonAsync("/api/v1/addresses", recipientRequest);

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

        var parcelResponse = await _authenticatedClient.PostAsJsonAsync("/api/v1/parcels", parcelRequest);
        var parcel = await parcelResponse.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);

        // Update status following valid transitions if needed
        if (status != ParcelStatus.LabelCreated)
        {
            var transitionPath = GetTransitionPath(ParcelStatus.LabelCreated, status);

            foreach (var targetStatus in transitionPath)
            {
                var patchDoc = $@"[
                    {{
                        ""op"": ""replace"",
                        ""path"": ""/status"",
                        ""value"": ""{targetStatus}""
                    }}
                ]";

                var patchResponse = await _authenticatedClient.PatchAsync(
                    $"/api/v1/parcels/{parcel!.Id}",
                    new StringContent(patchDoc, System.Text.Encoding.UTF8, "application/json-patch+json"));

                patchResponse.EnsureSuccessStatusCode();
            }
        }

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
