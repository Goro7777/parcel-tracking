using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ParcelTracking.Application.Data;
using ParcelTracking.Infrastructure.Data;

namespace ParcelTracking.IntegrationTests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestConnectionString = "Host=localhost;Port=5433;Database=parceltracking_test;Username=parcel;Password=parcel123";
    public const string TestApiKey = "dev-test-key-12345";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Remove the existing DbContext registrations
            var dbContextDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<ParcelTrackingDbContext>));
            if (dbContextDescriptor != null)
                services.Remove(dbContextDescriptor);

            var interfaceDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(IParcelTrackingDbContext));
            if (interfaceDescriptor != null)
                services.Remove(interfaceDescriptor);

            // Add test database
            services.AddDbContext<IParcelTrackingDbContext, ParcelTrackingDbContext>(options =>
                options.UseNpgsql(TestConnectionString));
        });
    }

    public HttpClient CreateAuthenticatedClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", TestApiKey);
        return client;
    }

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IParcelTrackingDbContext>() as ParcelTrackingDbContext;

        // Apply all pending migrations
        await db!.Database.MigrateAsync();

        // Clean the database
        await CleanDatabaseAsync();
    }

    public async Task CleanDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IParcelTrackingDbContext>() as ParcelTrackingDbContext;

        // Clean all data from tables
        await db!.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"TrackingEvents\" CASCADE");
        await db!.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"ParcelContentItems\" CASCADE");
        await db!.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"DeliveryConfirmations\" CASCADE");
        await db!.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"ParcelParcelWatcher\" CASCADE");
        await db!.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"Parcels\" RESTART IDENTITY CASCADE");
        await db!.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"Addresses\" RESTART IDENTITY CASCADE");
        await db!.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"ParcelWatchers\" RESTART IDENTITY CASCADE");
    }

    public new Task DisposeAsync() => Task.CompletedTask;
}

