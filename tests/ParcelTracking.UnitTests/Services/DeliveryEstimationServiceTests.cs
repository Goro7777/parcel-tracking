using ParcelTracking.Application.DTOs.DeliveryEstimation;
using ParcelTracking.Application.Enums;
using ParcelTracking.Application.Services;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Infrastructure.Localization;

namespace ParcelTracking.UnitTests.Services;

public class DeliveryEstimationServiceTests
{
    private readonly DeliveryEstimationService _service;

    public DeliveryEstimationServiceTests()
    {
        var timeZoneResolver = new SimpleTimeZoneResolver();
        _service = new DeliveryEstimationService(timeZoneResolver);
    }

    private static Parcel CreateTestParcel(
        ServiceType serviceType,
        string shipperCountry,
        string recipientCountry,
        DateTime createdAt,
        ParcelStatus status = ParcelStatus.LabelCreated)
    {
        return new Parcel
        {
            Id = 1,
            TrackingNumber = "TEST123",
            ServiceType = serviceType,
            Status = status,
            CreatedAt = createdAt,
            ShipperAddress = new Address
            {
                Id = 1,
                Street1 = "123 Main St",
                City = "Test City",
                State = "Test State",
                PostalCode = "12345",
                CountryCode = shipperCountry
            },
            RecipientAddress = new Address
            {
                Id = 2,
                Street1 = "456 Oak Ave",
                City = "Test City",
                State = "Test State",
                PostalCode = "67890",
                CountryCode = recipientCountry
            }
        };
    }

    [Fact]
    public void Calculate_DomesticStandard_ReturnsCorrectWindow()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.Equal(new DateOnly(2025, 1, 9), result.EarliestDelivery);  // Thursday (3 business days)
        Assert.Equal(new DateOnly(2025, 1, 13), result.LatestDelivery);   // Monday (5 business days)
        Assert.Equal(DeliveryConfidenceLevel.Low, result.Confidence);
    }

    [Fact]
    public void Calculate_InternationalExpress_AddsInternationalDays()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Express,
            shipperCountry: "US",
            recipientCountry: "GB",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        // Express (1-2) + International (3-5) = 4-7 business days
        Assert.Equal(new DateOnly(2025, 1, 10), result.EarliestDelivery); // Friday (4 business days)
        Assert.Equal(new DateOnly(2025, 1, 15), result.LatestDelivery);   // Wednesday (7 business days)
        Assert.Equal(DeliveryConfidenceLevel.Low, result.Confidence);
    }

    [Fact]
    public void Calculate_DomesticEconomy_ReturnsCorrectWindow()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Economy,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.Equal(new DateOnly(2025, 1, 13), result.EarliestDelivery);  // Monday (5 business days)
        Assert.Equal(new DateOnly(2025, 1, 15), result.LatestDelivery);    // Wednesday (7 business days)
        Assert.Equal(DeliveryConfidenceLevel.Low, result.Confidence);
    }

    [Fact]
    public void Calculate_DomesticOvernight_ReturnsNextBusinessDay()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Overnight,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.Equal(new DateOnly(2025, 1, 7), result.EarliestDelivery);  // Tuesday (1 business day)
        Assert.Equal(new DateOnly(2025, 1, 7), result.LatestDelivery);    // Tuesday (1 business day)
        Assert.Equal(DeliveryConfidenceLevel.Low, result.Confidence);
    }

    [Fact]
    public void Calculate_ShippedOnFriday_SkipsWeekend()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 3)); // Friday

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        // 3 business days from Friday: Mon, Tue, Wed
        Assert.Equal(new DateOnly(2025, 1, 8), result.EarliestDelivery);  // Wednesday
        // 5 business days from Friday: Mon, Tue, Wed, Thu, Fri
        Assert.Equal(new DateOnly(2025, 1, 10), result.LatestDelivery);   // Friday
    }

    [Fact]
    public void Calculate_InternationalEconomy_ReturnsWidestWindow()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Economy,
            shipperCountry: "US",
            recipientCountry: "CN",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        // Economy (5-7) + International (3-5) = 8-12 business days
        Assert.Equal(new DateOnly(2025, 1, 16), result.EarliestDelivery);  // 8 business days
        Assert.Equal(new DateOnly(2025, 1, 22), result.LatestDelivery);    // 12 business days
        Assert.Equal(DeliveryConfidenceLevel.Low, result.Confidence);
    }

    [Fact]
    public void Calculate_InTransitStatus_ReturnsMediumConfidence()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6),
            status: ParcelStatus.InTransit);

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.Equal(DeliveryConfidenceLevel.Medium, result.Confidence);
    }

    [Fact]
    public void Calculate_OutForDeliveryStatus_ReturnsHighConfidence()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Express,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6),
            status: ParcelStatus.OutForDelivery);

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.Equal(DeliveryConfidenceLevel.High, result.Confidence);
    }

    [Fact]
    public void Calculate_DeliveredStatus_ReturnsHighConfidence()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6),
            status: ParcelStatus.Delivered);

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.Equal(DeliveryConfidenceLevel.High, result.Confidence);
    }

    [Fact]
    public void Calculate_ExceptionStatus_ReturnsLowConfidence()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6),
            status: ParcelStatus.Exception);

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.Equal(DeliveryConfidenceLevel.Low, result.Confidence);
    }

    [Fact]
    public void Calculate_ReturnedStatus_ReturnsLowConfidence()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6),
            status: ParcelStatus.Returned);

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.Equal(DeliveryConfidenceLevel.Low, result.Confidence);
    }

    [Fact]
    public void Calculate_CountryCodesCaseInsensitive_RecognizesDomestic()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "us",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6));

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        // Should use domestic transit times (3-5 days), not international (6-10 days)
        Assert.Equal(new DateOnly(2025, 1, 9), result.EarliestDelivery);
        Assert.Equal(new DateOnly(2025, 1, 13), result.LatestDelivery);
    }

    [Fact]
    public void Recalculate_WithElapsedTime_AdjustsRemainingDays()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act - Recalculate from Wednesday (2 business days elapsed)
        var fromDate = new DateOnly(2025, 1, 8);
        var result = _service.Recalculate(parcel, fromDate);

        // Assert
        // Standard is 3-5 days, 2 days elapsed, so 1-3 days remaining from Wednesday
        Assert.Equal(new DateOnly(2025, 1, 9), result.EarliestDelivery);  // Thursday (1 day from Wed)
        Assert.Equal(new DateOnly(2025, 1, 13), result.LatestDelivery);   // Monday (3 days from Wed)
    }

    [Fact]
    public void Recalculate_WhenOverdue_ReturnsAtLeastOneDay()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Overnight,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act - Recalculate from Friday (4 business days elapsed, way overdue)
        var fromDate = new DateOnly(2025, 1, 10);
        var result = _service.Recalculate(parcel, fromDate);

        // Assert
        // Even though overdue, should still return at least 1 business day out
        Assert.Equal(new DateOnly(2025, 1, 13), result.EarliestDelivery);  // Monday (1 day from Fri)
        Assert.Equal(new DateOnly(2025, 1, 13), result.LatestDelivery);    // Monday (1 day from Fri)
    }

    [Fact]
    public void Recalculate_International_IncludesInternationalSurcharge()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Express,
            shipperCountry: "US",
            recipientCountry: "DE",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act - Recalculate from Tuesday (1 business day elapsed)
        var fromDate = new DateOnly(2025, 1, 7);
        var result = _service.Recalculate(parcel, fromDate);

        // Assert
        // Express international is 4-7 days, 1 day elapsed, so 3-6 days remaining
        Assert.Equal(new DateOnly(2025, 1, 10), result.EarliestDelivery); // Friday
        Assert.Equal(new DateOnly(2025, 1, 15), result.LatestDelivery);   // Wednesday
    }

    [Fact]
    public void Recalculate_WithExceptionStatus_ReturnsLowConfidence()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6),
            status: ParcelStatus.Exception);

        // Act
        var fromDate = new DateOnly(2025, 1, 8);
        var result = _service.Recalculate(parcel, fromDate);

        // Assert
        Assert.Equal(DeliveryConfidenceLevel.Low, result.Confidence);
    }

    [Fact]
    public void Calculate_ShippedOnSaturday_StartsCountingFromMonday()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Overnight,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 4)); // Saturday

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        // 1 business day from Saturday should be Monday (skip Sat, Sun)
        Assert.Equal(new DateOnly(2025, 1, 6), result.EarliestDelivery);  // Monday
        Assert.Equal(new DateOnly(2025, 1, 6), result.LatestDelivery);    // Monday
    }

    [Fact]
    public void Calculate_ShippedOnSunday_StartsCountingFromMonday()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Express,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 5)); // Sunday

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        // 1-2 business days from Sunday should be Mon-Tue
        Assert.Equal(new DateOnly(2025, 1, 6), result.EarliestDelivery);  // Monday
        Assert.Equal(new DateOnly(2025, 1, 7), result.LatestDelivery);    // Tuesday
    }

    [Fact]
    public void Calculate_AllServiceTypes_ReturnsValidWindows()
    {
        // Arrange & Act & Assert
        var serviceTypes = new[] 
        { 
            ServiceType.Economy, 
            ServiceType.Standard, 
            ServiceType.Express, 
            ServiceType.Overnight 
        };

        foreach (var serviceType in serviceTypes)
        {
            var parcel = CreateTestParcel(
                serviceType: serviceType,
                shipperCountry: "US",
                recipientCountry: "US",
                createdAt: new DateTime(2025, 1, 6)); // Monday

            var result = _service.Calculate(parcel);

            // Assert earliest is before or equal to latest
            Assert.True(result.EarliestDelivery <= result.LatestDelivery,
                $"ServiceType {serviceType} should have earliest before or equal to latest");
            
            // Assert dates are in the future
            Assert.True(result.EarliestDelivery > DateOnly.FromDateTime(parcel.CreatedAt.DateTime),
                $"ServiceType {serviceType} should have earliest delivery after creation");
        }
    }

    [Fact]
    public void Calculate_InternationalOvernight_AddsInternationalDays()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Overnight,
            shipperCountry: "CA",
            recipientCountry: "MX",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        // Overnight (1-1) + International (3-5) = 4-6 business days
        Assert.Equal(new DateOnly(2025, 1, 10), result.EarliestDelivery); // Friday
        Assert.Equal(new DateOnly(2025, 1, 14), result.LatestDelivery);   // Tuesday
    }

    [Fact]
    public void Recalculate_NoElapsedTime_ReturnsSameAsCalculate()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act
        var calculateResult = _service.Calculate(parcel);
        var recalculateResult = _service.Recalculate(parcel, new DateOnly(2025, 1, 6));

        // Assert
        Assert.Equal(calculateResult.EarliestDelivery, recalculateResult.EarliestDelivery);
        Assert.Equal(calculateResult.LatestDelivery, recalculateResult.LatestDelivery);
        Assert.Equal(calculateResult.Confidence, recalculateResult.Confidence);
    }

    [Fact]
    public void Recalculate_MidTransit_CalculatesRemainingTime()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Economy,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6),  // Monday
            status: ParcelStatus.InTransit);

        // Act - Recalculate from Friday (4 business days elapsed)
        var fromDate = new DateOnly(2025, 1, 10);
        var result = _service.Recalculate(parcel, fromDate);

        // Assert
        // Economy is 5-7 days, 4 days elapsed, so 1-3 days remaining
        Assert.Equal(new DateOnly(2025, 1, 13), result.EarliestDelivery); // Monday
        Assert.Equal(new DateOnly(2025, 1, 15), result.LatestDelivery);   // Wednesday
        Assert.Equal(DeliveryConfidenceLevel.Medium, result.Confidence);
    }

    [Fact]
    public void Recalculate_RecalculateFromWeekend_CountsCorrectly()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act - Recalculate from Saturday (unlikely but possible)
        var fromDate = new DateOnly(2025, 1, 11); // Saturday
        var result = _service.Recalculate(parcel, fromDate);

        // Assert
        // Should still calculate correctly by skipping the weekend
        Assert.True(result.EarliestDelivery.DayOfWeek is not DayOfWeek.Saturday 
            and not DayOfWeek.Sunday);
        Assert.True(result.LatestDelivery.DayOfWeek is not DayOfWeek.Saturday 
            and not DayOfWeek.Sunday);
    }

    [Fact]
    public void Calculate_PickedUpStatus_ReturnsLowConfidence()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6),
            status: ParcelStatus.PickedUp);

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.Equal(DeliveryConfidenceLevel.Low, result.Confidence);
    }

    [Fact]
    public void Recalculate_AfterMultipleWeeks_StillReturnsValidWindow()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6)); // Monday

        // Act - Recalculate from 2 weeks later
        var fromDate = new DateOnly(2025, 1, 20); // Monday, 10 business days elapsed
        var result = _service.Recalculate(parcel, fromDate);

        // Assert
        // Way overdue, but should still return minimum 1 day window
        Assert.Equal(new DateOnly(2025, 1, 21), result.EarliestDelivery);
        Assert.Equal(new DateOnly(2025, 1, 21), result.LatestDelivery);
    }

    [Fact]
    public void Calculate_TimeSensitiveParcel_IncludesTimezoneInformation()
    {
        // Arrange
        var parcel = new Parcel
        {
            Id = 1,
            TrackingNumber = "TEST123",
            ServiceType = ServiceType.Express,
            Status = ParcelStatus.LabelCreated,
            CreatedAt = new DateTime(2025, 3, 3), // Monday
            IsTimeSensitive = true,
            DeliveryTimePromise = new TimeOnly(20, 0), // 8:00 PM
            ShipperAddress = new Address
            {
                Id = 1,
                Street1 = "123 Main St",
                City = "New York",
                State = "NY",
                PostalCode = "10001",
                CountryCode = "US"
            },
            RecipientAddress = new Address
            {
                Id = 2,
                Street1 = "456 Oak Ave",
                City = "Chicago",
                State = "IL",
                PostalCode = "60601",
                CountryCode = "US"
            }
        };

        // Act
        var result = _service.Calculate(parcel);

        // Assert - Basic date calculations
        Assert.Equal(new DateOnly(2025, 3, 4), result.EarliestDelivery); // Tuesday (1 business day)
        Assert.Equal(new DateOnly(2025, 3, 5), result.LatestDelivery); // Wednesday (2 business days)

        // Assert - Timezone-specific fields
        Assert.True(result.IsTimeSensitive);
        Assert.NotNull(result.EarliestDeliveryTime);
        Assert.NotNull(result.LatestDeliveryTime);
        Assert.Equal("America/Chicago", result.DeliveryTimeZoneId);

        // Assert - Verify the time is set correctly
        Assert.Equal(20, result.EarliestDeliveryTime!.Value.Hour);
        Assert.Equal(0, result.EarliestDeliveryTime!.Value.Minute);
        Assert.Equal(20, result.LatestDeliveryTime!.Value.Hour);
        Assert.Equal(0, result.LatestDeliveryTime!.Value.Minute);
    }

    [Fact]
    public void Calculate_NonTimeSensitiveParcel_NoTimezoneInformation()
    {
        // Arrange
        var parcel = CreateTestParcel(
            serviceType: ServiceType.Standard,
            shipperCountry: "US",
            recipientCountry: "US",
            createdAt: new DateTime(2025, 1, 6));

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.False(result.IsTimeSensitive);
        Assert.Null(result.EarliestDeliveryTime);
        Assert.Null(result.LatestDeliveryTime);
        Assert.Null(result.DeliveryTimeZoneId);
    }

    [Fact]
    public void Calculate_TimeSensitiveInternational_UsesRecipientTimezone()
    {
        // Arrange
        var parcel = new Parcel
        {
            Id = 1,
            TrackingNumber = "TEST123",
            ServiceType = ServiceType.Express,
            Status = ParcelStatus.LabelCreated,
            CreatedAt = new DateTime(2025, 3, 3), // Monday
            IsTimeSensitive = true,
            DeliveryTimePromise = new TimeOnly(20, 0), // 8:00 PM local time
            ShipperAddress = new Address
            {
                Id = 1,
                Street1 = "123 Main St",
                City = "New York",
                State = "NY",
                PostalCode = "10001",
                CountryCode = "US"
            },
            RecipientAddress = new Address
            {
                Id = 2,
                Street1 = "10 Downing Street",
                City = "London",
                State = "England",
                PostalCode = "SW1A 2AA",
                CountryCode = "GB"
            }
        };

        // Act
        var result = _service.Calculate(parcel);

        // Assert
        Assert.True(result.IsTimeSensitive);
        Assert.Equal("Europe/London", result.DeliveryTimeZoneId);
        Assert.NotNull(result.EarliestDeliveryTime);
        Assert.NotNull(result.LatestDeliveryTime);
    }
}
