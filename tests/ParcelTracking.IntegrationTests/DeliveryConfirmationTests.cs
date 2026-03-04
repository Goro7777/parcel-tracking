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

public class DeliveryConfirmationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public DeliveryConfirmationTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedClient();
    }

    [Fact]
    public async Task CreateDeliveryConfirmation_WithValidData_ReturnsCreated()
    {
        // Arrange: Create a parcel in OutForDelivery status
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "Front door",
            SignatureImage = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var confirmation = await response.Content.ReadFromJsonAsync<DeliveryConfirmationDto>(JsonOptions);
        Assert.NotNull(confirmation);
        Assert.Equal(trackingNumber, confirmation.TrackingNumber);
        Assert.Equal("Jane Smith", confirmation.ReceivedBy);
        Assert.Equal("Front door", confirmation.DeliveryLocation);
        Assert.True(confirmation.HasSignature);
    }

    [Fact]
    public async Task CreateDeliveryConfirmation_WithoutSignature_ReturnsCreatedWithoutSignature()
    {
        // Arrange: Create a parcel in OutForDelivery status
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "John Doe",
            DeliveryLocation = "Mailroom",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var confirmation = await response.Content.ReadFromJsonAsync<DeliveryConfirmationDto>(JsonOptions);
        Assert.NotNull(confirmation);
        Assert.False(confirmation.HasSignature);
    }

    [Fact]
    public async Task CreateDeliveryConfirmation_WithMissingReceivedBy_ReturnsBadRequest()
    {
        // Arrange
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "",
            DeliveryLocation = "Front door",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("ReceivedBy", content);
    }

    [Fact]
    public async Task CreateDeliveryConfirmation_WithMissingDeliveryLocation_ReturnsBadRequest()
    {
        // Arrange
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("DeliveryLocation", content);
    }

    [Fact]
    public async Task CreateDeliveryConfirmation_WithFutureDeliveredAt_ReturnsBadRequest()
    {
        // Arrange
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "Front door",
            DeliveredAt = DateTimeOffset.UtcNow.AddDays(1) // Future date
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("future", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateDeliveryConfirmation_WithInvalidBase64_ReturnsBadRequest()
    {
        // Arrange
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "Front door",
            SignatureImage = "not-valid-base64!!!",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("base64", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateDeliveryConfirmation_WithNonExistentParcel_ReturnsNotFound()
    {
        // Arrange
        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "Front door",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            "/api/v1/parcels/PKG-NONEXISTENT/delivery-confirmation",
            confirmationRequest);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("not found", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateDeliveryConfirmation_WithInvalidStatus_ReturnsBadRequest()
    {
        // Arrange: Create a parcel in LabelCreated status (invalid for delivery)
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.LabelCreated);

        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "Front door",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Cannot confirm delivery", content);
        Assert.Contains("LabelCreated", content);
    }

    [Fact]
    public async Task CreateDeliveryConfirmation_Duplicate_ReturnsConflict()
    {
        // Arrange: Create a parcel and confirm delivery
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "Front door",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        // First confirmation - should succeed
        await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Act: Try to create duplicate
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("already exists", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetDeliveryConfirmation_WithExistingConfirmation_ReturnsOk()
    {
        // Arrange: Create a parcel and confirm delivery with signature
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "Front door",
            SignatureImage = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Act
        var response = await _client.GetAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = await response.Content.ReadFromJsonAsync<DeliveryConfirmationDetailDto>(JsonOptions);
        Assert.NotNull(detail);
        Assert.Equal(trackingNumber, detail.TrackingNumber);
        Assert.Equal("Jane Smith", detail.ReceivedBy);
        Assert.Equal("Front door", detail.DeliveryLocation);
        Assert.NotNull(detail.SignatureImage);
        Assert.Equal(confirmationRequest.SignatureImage, detail.SignatureImage);
        Assert.NotNull(detail.EstimatedDeliveryDate);
    }

    [Fact]
    public async Task GetDeliveryConfirmation_WithOnTimeDelivery_ReturnsIsOnTimeTrue()
    {
        // Arrange: Create a parcel with estimated delivery in the future
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        // Deliver before estimated date (which is in the future by default)
        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "Front door",
            DeliveredAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Act
        var response = await _client.GetAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation");

        // Assert
        var detail = await response.Content.ReadFromJsonAsync<DeliveryConfirmationDetailDto>(JsonOptions);
        Assert.NotNull(detail);
        Assert.True(detail.IsOnTime); // Should be on time since delivered before estimated date
    }

    [Fact]
    public async Task GetDeliveryConfirmation_WithNonExistentParcel_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync(
            "/api/v1/parcels/PKG-NONEXISTENT/delivery-confirmation");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("not found", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetDeliveryConfirmation_WithNoConfirmation_ReturnsNotFound()
    {
        // Arrange: Create a parcel but don't confirm delivery
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        // Act
        var response = await _client.GetAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("No delivery confirmation", content);
    }

    [Fact]
    public async Task GetDeliveryConfirmation_SameDayDifferentHours_IsOnTimeTrue()
    {
        // Arrange: Create a parcel in OutForDelivery status
        // The estimated delivery date is set automatically in the future
        var trackingNumber = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        // Deliver the parcel 2 hours ago
        // Since the estimated delivery is in the future (set by DeliveryEstimator),
        // delivering 2 hours ago is still on time
        var deliveryTime = DateTimeOffset.UtcNow.AddHours(-2);
        var confirmationRequest = new CreateDeliveryConfirmationRequest
        {
            ReceivedBy = "Jane Smith",
            DeliveryLocation = "Front door",
            DeliveredAt = deliveryTime
        };

        await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation",
            confirmationRequest);

        // Act
        var response = await _client.GetAsync(
            $"/api/v1/parcels/{trackingNumber}/delivery-confirmation");

        // Assert
        var detail = await response.Content.ReadFromJsonAsync<DeliveryConfirmationDetailDto>(JsonOptions);
        Assert.NotNull(detail);
        Assert.NotNull(detail.EstimatedDeliveryDate); // Should have an estimated date

        // IsOnTime should be true because we delivered before the estimated date
        // (which is automatically set in the future by DeliveryEstimator)
        Assert.True(detail.IsOnTime);

        // Verify the date comparison logic works: delivered date <= estimated date
        Assert.True(detail.DeliveredAt.Date <= detail.EstimatedDeliveryDate.Value.Date);
    }

    // Helper method to create a parcel with a specific status and return its tracking number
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

        var parcelResponse = await _client.PostAsJsonAsync("/api/v1/parcels", parcelRequest);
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

                var patchResponse = await _client.PatchAsync(
                    $"/api/v1/parcels/{parcel!.Id}",
                    new StringContent(patchDoc, System.Text.Encoding.UTF8, "application/json-patch+json"));

                patchResponse.EnsureSuccessStatusCode();
            }
        }

        return parcel!.TrackingNumber;
    }

    // Helper to get the transition path from one status to another
    private static List<ParcelStatus> GetTransitionPath(ParcelStatus from, ParcelStatus to)
    {
        // Define the standard delivery path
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
        {
            return new List<ParcelStatus>();
        }

        // Return the path excluding the starting status
        return deliveryPath.Skip(fromIndex + 1).Take(toIndex - fromIndex).ToList();
    }
}
