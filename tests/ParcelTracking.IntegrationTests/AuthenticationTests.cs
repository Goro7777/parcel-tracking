using System.Net;

namespace ParcelTracking.IntegrationTests;

public class AuthenticationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public AuthenticationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AuthenticatedEndpoint_WithoutApiKey_ReturnsUnauthorized()
    {
        // Arrange - Create unauthenticated client
        var client = _factory.CreateClient();

        // Act - Try to access protected endpoint
        var response = await client.GetAsync("/api/v1/addresses?page=1&pageSize=10");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AuthenticatedEndpoint_WithInvalidApiKey_ReturnsUnauthorized()
    {
        // Arrange
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "wrong-api-key");

        // Act
        var response = await client.GetAsync("/api/v1/addresses?page=1&pageSize=10");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AuthenticatedEndpoint_WithValidApiKey_ReturnsSuccess()
    {
        // Arrange
        var client = _factory.CreateAuthenticatedClient();

        // Act
        var response = await client.GetAsync("/api/v1/addresses?page=1&pageSize=10");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task TrackingEndpoint_WithoutApiKey_ReturnsNotFound()
    {
        // Arrange - Create unauthenticated client (tracking is public)
        var client = _factory.CreateClient();

        // Act - Try to track with non-existent tracking number
        var response = await client.GetAsync("/api/v1/tracking/PKT-00000001");

        // Assert - Should not get 401 Unauthorized, should get 404 Not Found
        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/addresses")]
    [InlineData("/api/v1/parcels")]
    [InlineData("/api/v1/analytics/parcel-count-by-status")]
    public async Task ProtectedEndpoints_WithoutAuth_ReturnUnauthorized(string endpoint)
    {
        // Arrange
        var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync(endpoint);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
