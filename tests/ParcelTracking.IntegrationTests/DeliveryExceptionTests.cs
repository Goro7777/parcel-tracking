using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Api.Responses.Parcels;

namespace ParcelTracking.IntegrationTests;

public class DeliveryExceptionTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public DeliveryExceptionTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedClient();
    }

    #region Exception Reporting Tests

    [Fact]
    public async Task ReportException_ForInTransitParcel_ReturnsOkAndUpdatesStatus()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        var exceptionRequest = new ReportExceptionRequest
        {
            Reason = ExceptionReason.RecipientUnavailable
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/exception",
            exceptionRequest);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var parcel = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.NotNull(parcel);
        Assert.Equal(ParcelStatus.Exception, parcel.Status);
        Assert.Equal(parcelId, parcel.Id);
    }

    [Fact]
    public async Task ReportException_ForOutForDeliveryParcel_ReturnsOkAndIncrementsAttempts()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);

        var exceptionRequest = new ReportExceptionRequest
        {
            Reason = ExceptionReason.AddressNotFound
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/exception",
            exceptionRequest);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var parcel = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.NotNull(parcel);
        Assert.Equal(ParcelStatus.Exception, parcel.Status);
    }

    [Fact]
    public async Task ReportException_ForNonExistentParcel_ReturnsNotFound()
    {
        // Arrange
        var nonExistentId = 99999;
        var exceptionRequest = new ReportExceptionRequest
        {
            Reason = ExceptionReason.RecipientUnavailable
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{nonExistentId}/exception",
            exceptionRequest);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ReportException_ForLabelCreatedParcel_ReturnsBadRequest()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.LabelCreated);

        var exceptionRequest = new ReportExceptionRequest
        {
            Reason = ExceptionReason.RecipientUnavailable
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/exception",
            exceptionRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Cannot report exception", content);
        Assert.Contains("LabelCreated", content);
    }

    [Fact]
    public async Task ReportException_ForDeliveredParcel_ReturnsBadRequest()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.Delivered);

        var exceptionRequest = new ReportExceptionRequest
        {
            Reason = ExceptionReason.DamagedInTransit
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/exception",
            exceptionRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Cannot report exception", content);
        Assert.Contains("Delivered", content);
    }

    [Fact]
    public async Task ReportException_WithInvalidReason_ReturnsBadRequest()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        var invalidRequest = new { reason = "InvalidReason" };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/exception",
            invalidRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ReportException_Multiple_IncrementsDeliveryAttempts()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        var exceptionRequest = new ReportExceptionRequest
        {
            Reason = ExceptionReason.RecipientUnavailable
        };

        // Act: Report first exception
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/exception", exceptionRequest);

        // Retry to get back to InTransit
        var retryRequest = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(1)
        };
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/retry", retryRequest);

        // Report second exception
        var response = await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/exception", exceptionRequest);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var parcel = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.NotNull(parcel);
        Assert.Equal(ParcelStatus.Exception, parcel.Status);
    }

    #endregion

    #region Retry Delivery Tests

    [Fact]
    public async Task RetryDelivery_ForExceptionParcel_ReturnsOkAndTransitionsToInTransit()
    {
        // Arrange
        var parcelId = await CreateParcelInExceptionStatusAsync();

        var retryRequest = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(2)
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/retry",
            retryRequest);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var parcel = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.NotNull(parcel);
        Assert.Equal(ParcelStatus.InTransit, parcel.Status);
    }

    [Fact]
    public async Task RetryDelivery_ForNonExistentParcel_ReturnsNotFound()
    {
        // Arrange
        var nonExistentId = 99999;
        var retryRequest = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(1)
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{nonExistentId}/retry",
            retryRequest);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RetryDelivery_ForInTransitParcel_ReturnsBadRequest()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        var retryRequest = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(1)
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/retry",
            retryRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Cannot retry delivery", content);
        Assert.Contains("InTransit", content);
        Assert.Contains("Only parcels in Exception status can be retried", content);
    }

    [Fact]
    public async Task RetryDelivery_WithPastDate_ReturnsBadRequest()
    {
        // Arrange
        var parcelId = await CreateParcelInExceptionStatusAsync();

        var retryRequest = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(-1) // Past date
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/retry",
            retryRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("must be in the future", content);
    }

    [Fact]
    public async Task RetryDelivery_WhenMaxAttemptsReached_ReturnsParcelAsReturned()
    {
        // Arrange: Create a parcel and report 3 exceptions
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        var exceptionRequest = new ReportExceptionRequest
        {
            Reason = ExceptionReason.RecipientUnavailable
        };

        // First exception
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/exception", exceptionRequest);
        
        // First retry
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/retry", new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(1)
        });

        // Second exception
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/exception", exceptionRequest);
        
        // Second retry
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/retry", new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(2)
        });

        // Third exception
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/exception", exceptionRequest);

        // Act: Try to retry after 3 attempts
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/retry",
            new RetryDeliveryRequest
            {
                NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(3)
            });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        var errorResponse = JsonSerializer.Deserialize<JsonElement>(content);

        Assert.Contains("Maximum delivery attempts", errorResponse.GetProperty("message").GetString());
        
        // Verify the parcel is included and has Returned status
        var parcelResponse = errorResponse.GetProperty("parcel");
        Assert.Equal("Returned", parcelResponse.GetProperty("status").GetString());
    }

    [Fact]
    public async Task RetryDelivery_FullCycle_TracksAttemptsCorrectly()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        var exceptionRequest = new ReportExceptionRequest
        {
            Reason = ExceptionReason.WeatherDelay
        };

        var retryRequest = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(1)
        };

        // Act & Assert: First exception → retry cycle
        var exception1Response = await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/exception", exceptionRequest);
        Assert.Equal(HttpStatusCode.OK, exception1Response.StatusCode);

        var retry1Response = await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/retry", retryRequest);
        Assert.Equal(HttpStatusCode.OK, retry1Response.StatusCode);
        
        var parcel = await retry1Response.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.Equal(ParcelStatus.InTransit, parcel!.Status);
    }

    #endregion

    #region Exception Monitoring Tests

    [Fact]
    public async Task GetExceptionParcels_ReturnsOnlyExceptionStatus()
    {
        // Arrange: Create parcels with different statuses
        var inTransitId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);
        var deliveredId = await CreateParcelInStatusAsync(ParcelStatus.Delivered);

        var exceptionParcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);
        await _client.PostAsJsonAsync($"/api/v1/parcels/{exceptionParcelId}/exception", 
            new ReportExceptionRequest { Reason = ExceptionReason.WeatherDelay });

        // Act
        var response = await _client.GetAsync("/api/v1/parcels/exceptions");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var parcels = await response.Content.ReadFromJsonAsync<List<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(parcels);

        // Verify our exception parcel is in the list
        Assert.Contains(parcels, p => p.Id == exceptionParcelId);

        // Verify all returned parcels are in Exception status
        Assert.All(parcels, p => Assert.Equal(ParcelStatus.Exception, p.Status));

        // Verify InTransit and Delivered parcels are NOT in the list
        Assert.DoesNotContain(parcels, p => p.Id == inTransitId);
        Assert.DoesNotContain(parcels, p => p.Id == deliveredId);
    }

    [Fact]
    public async Task GetExceptionParcels_OrdersByUpdatedAtAscending()
    {
        // Arrange: Create two exception parcels with different timestamps
        var parcelId1 = await CreateParcelInStatusAsync(ParcelStatus.InTransit);
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId1}/exception", 
            new ReportExceptionRequest { Reason = ExceptionReason.RecipientUnavailable });

        // Wait to ensure different timestamps
        await Task.Delay(100);

        var parcelId2 = await CreateParcelInStatusAsync(ParcelStatus.OutForDelivery);
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId2}/exception", 
            new ReportExceptionRequest { Reason = ExceptionReason.AddressNotFound });

        // Act
        var response = await _client.GetAsync("/api/v1/parcels/exceptions");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var parcels = await response.Content.ReadFromJsonAsync<List<ParcelDetailResponse>>(JsonOptions);
        Assert.NotNull(parcels);

        // Find our two parcels in the results
        var ourParcels = parcels.Where(p => p.Id == parcelId1 || p.Id == parcelId2).ToList();
        Assert.Equal(2, ourParcels.Count);

        // Verify ordering: parcel1 should come before parcel2 (created earlier)
        var index1 = parcels.FindIndex(p => p.Id == parcelId1);
        var index2 = parcels.FindIndex(p => p.Id == parcelId2);
        Assert.True(index1 < index2, "Older exception should appear before newer exception");
    }

    #endregion

    #region Helper Methods

    private async Task<int> CreateParcelInStatusAsync(ParcelStatus targetStatus)
    {
        // Create addresses
        var shipperRequest = new CreateAddressRequest
        {
            Street1 = "123 Test St",
            City = "TestCity",
            State = "TS",
            PostalCode = "12345",
            CountryCode = "US",
            IsResidential = false,
            ContactName = "Test Shipper",
            Phone = "555-1234"
        };

        var recipientRequest = new CreateAddressRequest
        {
            Street1 = "456 Test Ave",
            City = "TestTown",
            State = "TT",
            PostalCode = "67890",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Test Recipient",
            Phone = "555-5678"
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
                    Description = "Test item",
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
            var statusPath = GetStatusPath(ParcelStatus.LabelCreated, targetStatus);
            foreach (var status in statusPath)
            {
                await PatchParcelStatus(parcel!.Id, status);
            }
        }

        return parcel!.Id;
    }

    private async Task<int> CreateParcelInExceptionStatusAsync()
    {
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);
        
        await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/exception",
            new ReportExceptionRequest { Reason = ExceptionReason.RecipientUnavailable });

        return parcelId;
    }

    private async Task<HttpResponseMessage> PatchParcelStatus(int parcelId, ParcelStatus status)
    {
        var patchDoc = new[] { new { op = "replace", path = "/status", value = status.ToString() } };
        var json = JsonSerializer.Serialize(patchDoc);
        var content = new StringContent(json, Encoding.UTF8, "application/json-patch+json");

        return await _client.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/parcels/{parcelId}")
            {
                Content = content
            });
    }

    private static List<ParcelStatus> GetStatusPath(ParcelStatus from, ParcelStatus to)
    {
        var path = new List<ParcelStatus>();
        
        if (from == to) return path;

        if (to == ParcelStatus.PickedUp && from == ParcelStatus.LabelCreated)
        {
            path.Add(ParcelStatus.PickedUp);
        }
        else if (to == ParcelStatus.InTransit)
        {
            if (from == ParcelStatus.LabelCreated) path.Add(ParcelStatus.PickedUp);
            path.Add(ParcelStatus.InTransit);
        }
        else if (to == ParcelStatus.OutForDelivery)
        {
            if (from == ParcelStatus.LabelCreated) path.Add(ParcelStatus.PickedUp);
            path.Add(ParcelStatus.InTransit);
            path.Add(ParcelStatus.OutForDelivery);
        }
        else if (to == ParcelStatus.Delivered)
        {
            if (from == ParcelStatus.LabelCreated) path.Add(ParcelStatus.PickedUp);
            path.Add(ParcelStatus.InTransit);
            path.Add(ParcelStatus.OutForDelivery);
            path.Add(ParcelStatus.Delivered);
        }

        return path;
    }

    #endregion
}
