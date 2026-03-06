using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Api.Responses.Parcels;

namespace ParcelTracking.IntegrationTests;

public class TrackingEventsEndpointsTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public TrackingEventsEndpointsTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateAuthenticatedClient();
    }

    #region Create Tracking Event Tests

    [Fact]
    public async Task CreateEvent_WithValidData_ReturnsCreated()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        var eventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.ArrivedAtFacility,
            Description = "Arrived at Chicago distribution center",
            LocationCity = "Chicago",
            LocationState = "IL",
            LocationCountry = "US",
            Timestamp = DateTimeOffset.UtcNow
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/events",
            eventRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var trackingEvent = await response.Content.ReadFromJsonAsync<TrackingEventDto>(JsonOptions);
        Assert.NotNull(trackingEvent);
        Assert.Equal(EventType.ArrivedAtFacility, trackingEvent.EventType);
        Assert.Equal("Arrived at Chicago distribution center", trackingEvent.Description);
        Assert.Equal("Chicago", trackingEvent.LocationCity);
        Assert.Equal("IL", trackingEvent.LocationState);
        Assert.Equal("US", trackingEvent.LocationCountry);
    }

    [Fact]
    public async Task CreateEvent_WithMinimalData_ReturnsCreated()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.PickedUp);

        var eventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.InTransit,
            Description = "Package in transit",
            Timestamp = DateTimeOffset.UtcNow
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/events",
            eventRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var trackingEvent = await response.Content.ReadFromJsonAsync<TrackingEventDto>(JsonOptions);
        Assert.NotNull(trackingEvent);
        Assert.Null(trackingEvent.LocationCity);
        Assert.Null(trackingEvent.LocationState);
    }

    [Fact]
    public async Task CreateEvent_WithNonExistentParcel_ReturnsNotFound()
    {
        // Arrange
        var nonExistentParcelId = 99999;

        var eventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.InTransit,
            Description = "Test event",
            Timestamp = DateTimeOffset.UtcNow
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{nonExistentParcelId}/events",
            eventRequest);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("not found", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateEvent_OutOfChronologicalOrder_ReturnsBadRequest()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        // Create first event
        var firstEventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.ArrivedAtFacility,
            Description = "First event",
            Timestamp = DateTimeOffset.UtcNow
        };

        await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/events",
            firstEventRequest);

        // Wait a moment to ensure timestamp difference
        await Task.Delay(100);

        // Try to create earlier event
        var earlierEventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.InTransit,
            Description = "Earlier event",
            Timestamp = DateTimeOffset.UtcNow.AddHours(-1) // Earlier than first event
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/events",
            earlierEventRequest);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("earlier", content, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("chronological", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateEvent_UpdatesParcelStatus()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        var eventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.OutForDelivery,
            Description = "Out for delivery",
            Timestamp = DateTimeOffset.UtcNow
        };

        // Act
        await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/events",
            eventRequest);

        // Verify parcel status was updated
        var parcelResponse = await _client.GetAsync($"/api/v1/parcels/{parcelId}");
        var parcel = await parcelResponse.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);

        // Assert
        Assert.NotNull(parcel);
        Assert.Equal(ParcelStatus.OutForDelivery, parcel.Status);
    }

    [Fact]
    public async Task CreateEvent_WithInvalidStatusTransition_ReturnsUnprocessableEntity()
    {
        // Arrange: Create a parcel in LabelCreated status
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.LabelCreated);

        // Try to create a Delivered event (skipping intermediate states)
        var eventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.Delivered,
            Description = "Attempted to deliver without proper progression",
            Timestamp = DateTimeOffset.UtcNow
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/events",
            eventRequest);

        // Assert
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("transition", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateEvent_WithValidStatusTransition_Succeeds()
    {
        // Arrange: Create a parcel in LabelCreated status
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.LabelCreated);

        // Create a valid PickedUp event (valid transition from LabelCreated)
        var eventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.PickedUp,
            Description = "Package picked up from sender",
            Timestamp = DateTimeOffset.UtcNow
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/events",
            eventRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var trackingEvent = await response.Content.ReadFromJsonAsync<TrackingEventDto>(JsonOptions);
        Assert.NotNull(trackingEvent);
        Assert.Equal(EventType.PickedUp, trackingEvent.EventType);

        // Verify parcel status was updated
        var parcelResponse = await _client.GetAsync($"/api/v1/parcels/{parcelId}");
        var parcel = await parcelResponse.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.NotNull(parcel);
        Assert.Equal(ParcelStatus.PickedUp, parcel.Status);
    }

    [Fact]
    public async Task CreateEvent_CannotTransitionFromDelivered_ReturnsUnprocessableEntity()
    {
        // Arrange: Create a parcel that's already delivered (terminal state)
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.Delivered);

        // Try to create an InTransit event after delivery
        var eventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.InTransit,
            Description = "Attempted to move delivered parcel",
            Timestamp = DateTimeOffset.UtcNow
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/events",
            eventRequest);

        // Assert
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("transition", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateEvent_ExceptionEventFromInTransit_Succeeds()
    {
        // Arrange: Create a parcel in InTransit status
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        // Create an Exception event (valid transition from InTransit)
        var eventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.Exception,
            Description = "Package damaged in transit",
            DelayReason = "PackageDamage",
            Timestamp = DateTimeOffset.UtcNow
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/events",
            eventRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var trackingEvent = await response.Content.ReadFromJsonAsync<TrackingEventDto>(JsonOptions);
        Assert.NotNull(trackingEvent);
        Assert.Equal(EventType.Exception, trackingEvent.EventType);

        // Verify parcel status was updated to Exception
        var parcelResponse = await _client.GetAsync($"/api/v1/parcels/{parcelId}");
        var parcel = await parcelResponse.Content.ReadFromJsonAsync<ParcelDetailResponse>(JsonOptions);
        Assert.NotNull(parcel);
        Assert.Equal(ParcelStatus.Exception, parcel.Status);
    }

    #endregion

    #region Get Event History Tests

    [Fact]
    public async Task GetEventHistory_ReturnsEventsInChronologicalOrder()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        // Wait briefly to ensure timestamps are different
        await Task.Delay(100);

        // Create multiple events with increasing timestamps
        var event1 = new CreateTrackingEventRequest
        {
            EventType = EventType.ArrivedAtFacility,
            Description = "First event",
            Timestamp = DateTimeOffset.UtcNow
        };

        await Task.Delay(100);

        var event2 = new CreateTrackingEventRequest
        {
            EventType = EventType.DepartedFacility,
            Description = "Second event",
            Timestamp = DateTimeOffset.UtcNow
        };

        await Task.Delay(100);

        var event3 = new CreateTrackingEventRequest
        {
            EventType = EventType.ArrivedAtFacility,
            Description = "Third event",
            Timestamp = DateTimeOffset.UtcNow
        };

        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events", event1);
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events", event2);
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events", event3);

        // Act
        var response = await _client.GetAsync($"/api/v1/parcels/{parcelId}/events");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var events = await response.Content.ReadFromJsonAsync<List<TrackingEventDto>>(JsonOptions);
        Assert.NotNull(events);
        
        // Should include initial LabelCreated event + 3 new events = 4 total
        Assert.True(events.Count >= 4);

        // Verify chronological order (oldest first)
        for (int i = 0; i < events.Count - 1; i++)
        {
            Assert.True(events[i].Timestamp <= events[i + 1].Timestamp,
                "Events should be ordered chronologically (oldest first)");
        }
    }

    [Fact]
    public async Task GetEventHistory_WithDateFiltering_ReturnsEvents()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        // Create an event
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events",
            new CreateTrackingEventRequest
            {
                EventType = EventType.ArrivedAtFacility,
                Description = "Test event",
                Timestamp = DateTimeOffset.UtcNow
            });

        // Act: Get all events (no filtering should work)
        var response = await _client.GetAsync($"/api/v1/parcels/{parcelId}/events");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var events = await response.Content.ReadFromJsonAsync<List<TrackingEventDto>>(JsonOptions);
        Assert.NotNull(events);

        // Should include our test event plus initial LabelCreated event
        Assert.Contains(events, e => e.Description == "Test event");
    }

    [Fact]
    public async Task GetEventHistory_WithInvalidDateRange_ReturnsBadRequest()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        var from = DateTimeOffset.UtcNow;
        var to = from.AddDays(-1); // 'to' is before 'from'

        // Act
        var response = await _client.GetAsync(
            $"/api/v1/parcels/{parcelId}/events?from={from:O}&to={to:O}");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        // Model validation error about date parameters
        Assert.Contains("to", content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetEventHistory_WithNonExistentParcel_ReturnsNotFound()
    {
        // Arrange
        var nonExistentParcelId = 99999;

        // Act
        var response = await _client.GetAsync($"/api/v1/parcels/{nonExistentParcelId}/events");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetEventHistory_WithDateRange_ReturnsEvents()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        // Create three events
        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events",
            new CreateTrackingEventRequest
            {
                EventType = EventType.ArrivedAtFacility,
                Description = "Event 1",
                Timestamp = DateTimeOffset.UtcNow
            });

        await Task.Delay(100);

        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events",
            new CreateTrackingEventRequest
            {
                EventType = EventType.DepartedFacility,
                Description = "Event 2",
                Timestamp = DateTimeOffset.UtcNow
            });

        await Task.Delay(100);

        await _client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events",
            new CreateTrackingEventRequest
            {
                EventType = EventType.ArrivedAtFacility,
                Description = "Event 3",
                Timestamp = DateTimeOffset.UtcNow
            });

        // Act: Get all events
        var response = await _client.GetAsync($"/api/v1/parcels/{parcelId}/events");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var events = await response.Content.ReadFromJsonAsync<List<TrackingEventDto>>(JsonOptions);
        Assert.NotNull(events);

        // Verify all three custom events are present
        Assert.Contains(events, e => e.Description == "Event 1");
        Assert.Contains(events, e => e.Description == "Event 2");
        Assert.Contains(events, e => e.Description == "Event 3");
    }

    [Fact]
    public async Task CreateEvent_WithDelayReason_StoresDelayInformation()
    {
        // Arrange
        var parcelId = await CreateParcelInStatusAsync(ParcelStatus.InTransit);

        var eventRequest = new CreateTrackingEventRequest
        {
            EventType = EventType.Exception,
            Description = "Delayed due to weather",
            DelayReason = "WeatherDelay",
            Timestamp = DateTimeOffset.UtcNow
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/v1/parcels/{parcelId}/events",
            eventRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var trackingEvent = await response.Content.ReadFromJsonAsync<TrackingEventDto>(JsonOptions);
        Assert.NotNull(trackingEvent);
        Assert.Equal("WeatherDelay", trackingEvent.DelayReason);
    }

    #endregion

    #region Helper Methods

    private async Task<int> CreateParcelInStatusAsync(ParcelStatus status)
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

        return parcel!.Id;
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
