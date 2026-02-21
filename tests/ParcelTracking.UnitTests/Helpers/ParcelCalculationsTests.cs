using ParcelTracking.Application.Helpers;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.UnitTests.Helpers;

public class ParcelCalculationsTests
{
    [Fact]
    public void CalculateDaysInTransit_WhenDelivered_ReturnsFixedCount()
    {
        // Arrange
        var createdAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var deliveredAt = new DateTimeOffset(2026, 1, 4, 0, 0, 0, TimeSpan.Zero);

        // Act
        var result = ParcelCalculations.CalculateDaysInTransit(createdAt, deliveredAt);

        // Assert
        Assert.Equal(3, result);
    }

    [Fact]
    public void CalculateDaysInTransit_WhenInTransit_CalculatesFromCreatedToNow()
    {
        // Arrange
        var createdAt = DateTimeOffset.UtcNow.AddDays(-5);
        DateTimeOffset? deliveredAt = null;

        // Act
        var result = ParcelCalculations.CalculateDaysInTransit(createdAt, deliveredAt);

        // Assert
        Assert.Equal(5, result);
    }

    [Fact]
    public void CalculateDaysInTransit_WhenCreatedToday_ReturnsZero()
    {
        // Arrange
        var createdAt = DateTimeOffset.UtcNow;
        DateTimeOffset? deliveredAt = null;

        // Act
        var result = ParcelCalculations.CalculateDaysInTransit(createdAt, deliveredAt);

        // Assert
        Assert.Equal(0, result);
    }

    [Fact]
    public void CalculateDaysInTransit_WithPartialDays_TruncatesToWholeDays()
    {
        // Arrange
        var createdAt = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);
        var deliveredAt = new DateTimeOffset(2026, 1, 3, 20, 0, 0, TimeSpan.Zero);

        // Act
        var result = ParcelCalculations.CalculateDaysInTransit(createdAt, deliveredAt);

        // Assert
        Assert.Equal(2, result); // 2.5 days truncates to 2
    }

    [Fact]
    public void IsDelivered_WhenDelivered_ReturnsTrue()
    {
        // Arrange
        var status = ParcelStatus.Delivered;

        // Act
        var result = ParcelCalculations.IsDelivered(status);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void IsDelivered_WhenInTransit_ReturnsFalse()
    {
        // Arrange
        var status = ParcelStatus.InTransit;

        // Act
        var result = ParcelCalculations.IsDelivered(status);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void IsDelivered_WhenLabelCreated_ReturnsFalse()
    {
        // Arrange
        var status = ParcelStatus.LabelCreated;

        // Act
        var result = ParcelCalculations.IsDelivered(status);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void IsDelivered_WhenOutForDelivery_ReturnsFalse()
    {
        // Arrange
        var status = ParcelStatus.OutForDelivery;

        // Act
        var result = ParcelCalculations.IsDelivered(status);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void IsDelivered_WhenException_ReturnsFalse()
    {
        // Arrange
        var status = ParcelStatus.Exception;

        // Act
        var result = ParcelCalculations.IsDelivered(status);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void IsDelivered_WhenReturned_ReturnsFalse()
    {
        // Arrange
        var status = ParcelStatus.Returned;

        // Act
        var result = ParcelCalculations.IsDelivered(status);

        // Assert
        Assert.False(result);
    }
}
