using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Newtonsoft.Json;
using ParcelTracking.Api.Responses.Parcels;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.IntegrationTests;

public class ParcelPatchTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ParcelPatchTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedClient();
    }

    private async Task<HttpResponseMessage> PatchParcel(int id, params object[] operations)
    {
        var content = new StringContent(
            JsonConvert.SerializeObject(operations),
            Encoding.UTF8,
            "application/json-patch+json");

        return await _client.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/parcels/{id}")
            {
                Content = content
            });
    }

    private async Task<int> CreateTestParcel(ParcelStatus initialStatus)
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

        var shipper = await shipperResponse.Content.ReadFromJsonAsync<AddressDto>();
        var recipient = await recipientResponse.Content.ReadFromJsonAsync<AddressDto>();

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

        // If status needs to be changed from default LabelCreated
        if (initialStatus != ParcelStatus.LabelCreated)
        {
            // Update status through patch to get to desired state
            var statusPath = GetStatusPath(ParcelStatus.LabelCreated, initialStatus);
            foreach (var status in statusPath)
            {
                await PatchParcel(parcel!.Id, new { op = "replace", path = "/status", value = status.ToString() });
            }
        }

        return parcel!.Id;
    }

    private static List<ParcelStatus> GetStatusPath(ParcelStatus from, ParcelStatus to)
    {
        var path = new List<ParcelStatus>();
        
        if (from == to) return path;

        // Simple path traversal for common cases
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

    [Fact]
    public async Task Patch_ValidStatusTransition_Returns200()
    {
        // Arrange: create a parcel in LabelCreated state
        var parcelId = await CreateTestParcel(ParcelStatus.LabelCreated);

        // Act
        var response = await PatchParcel(parcelId,
            new { op = "replace", path = "/status", value = "PickedUp" });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.Equal(ParcelStatus.PickedUp, body!.Status);
    }

    [Fact]
    public async Task Patch_InvalidTransition_Returns422()
    {
        // Arrange
        var parcelId = await CreateTestParcel(ParcelStatus.LabelCreated);

        // Act: try to skip directly to Delivered
        var response = await PatchParcel(parcelId,
            new { op = "replace", path = "/status", value = "Delivered" });

        // Assert
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errorBody = await response.Content.ReadAsStringAsync();
        Assert.Contains("invalid_transition", errorBody);
        Assert.Contains("LabelCreated", errorBody);
        Assert.Contains("Delivered", errorBody);
    }

    [Fact]
    public async Task Patch_TerminalState_Returns422()
    {
        // Arrange: create a delivered parcel
        var parcelId = await CreateTestParcel(ParcelStatus.Delivered);

        // Act: try to change status of delivered parcel
        var response = await PatchParcel(parcelId,
            new { op = "replace", path = "/status", value = "InTransit" });

        // Assert
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errorBody = await response.Content.ReadAsStringAsync();
        Assert.Contains("terminal_state", errorBody);
        Assert.Contains("Delivered", errorBody);
    }

    [Fact]
    public async Task Patch_UpdateDescription_Returns200()
    {
        // Arrange
        var parcelId = await CreateTestParcel(ParcelStatus.LabelCreated);

        // Act
        var response = await PatchParcel(parcelId,
            new { op = "replace", path = "/description", value = "Updated description" });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.Equal("Updated description", body!.Description);
    }

    [Fact]
    public async Task Patch_MultipleOperations_Returns200()
    {
        // Arrange
        var parcelId = await CreateTestParcel(ParcelStatus.LabelCreated);

        // Act: update both description and status
        var response = await PatchParcel(parcelId,
            new { op = "replace", path = "/description", value = "Fragile electronics" },
            new { op = "replace", path = "/status", value = "PickedUp" });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.Equal("Fragile electronics", body!.Description);
        Assert.Equal(ParcelStatus.PickedUp, body.Status);
    }

    [Fact]
    public async Task Patch_NonExistentParcel_Returns404()
    {
        // Act
        var response = await PatchParcel(99999,
            new { op = "replace", path = "/status", value = "PickedUp" });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Patch_UpdateServiceType_Returns200()
    {
        // Arrange
        var parcelId = await CreateTestParcel(ParcelStatus.LabelCreated);

        // Act
        var response = await PatchParcel(parcelId,
            new { op = "replace", path = "/serviceType", value = "Express" });

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.Equal(ServiceType.Express, body!.ServiceType);
    }
}
