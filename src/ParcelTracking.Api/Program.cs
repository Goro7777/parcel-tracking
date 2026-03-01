using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using ParcelTracking.Api.Authentication;
using ParcelTracking.Api.ExceptionHandlers;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.Services;
using ParcelTracking.Infrastructure.Data;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// EF Core
builder.Services.AddDbContext<IParcelTrackingDbContext, ParcelTrackingDbContext>(options =>
{
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"));

    // Enable query logging in development
    if (builder.Environment.IsDevelopment())
    {
        options.LogTo(Console.WriteLine, LogLevel.Information)
               .EnableSensitiveDataLogging();
    }
});

// Register services
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<IParcelService, ParcelService>();
builder.Services.AddScoped<ITrackingEventService, TrackingEventService>();
builder.Services.AddScoped<IDeliveryConfirmationService, DeliveryConfirmationService>();
builder.Services.AddScoped<IDeliveryEstimationService, DeliveryEstimationService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();

// Response Caching
builder.Services.AddResponseCaching();

// Problem Details (RFC 7807)
builder.Services.AddProblemDetails();

// Exception Handlers
builder.Services.AddExceptionHandler<InvalidStatusTransitionExceptionHandler>();
builder.Services.AddExceptionHandler<TerminalStateExceptionHandler>();

// Authentication
builder.Services.AddAuthentication("ApiKey")
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
        "ApiKey", options => { });

builder.Services.AddAuthorization();

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer(async (document, context, cancellationToken) =>
    {
        document.Info = new()
        {
            Title = "Parcel Tracking API",
            Version = "v1",
            Description = "A production-grade REST API for parcel registration, tracking, and delivery management.",
            Contact = new OpenApiContact
            {
                Name = "API Support",
                Email = "support@parceltracking.example.com"
            }
        };
    });

    options.AddDocumentTransformer((document, context, ct) =>
    {
        var securitySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["ApiKey"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                Name = "X-Api-Key",
                In = ParameterLocation.Header,
                Description = "API key passed in the X-Api-Key header"
            }
        };

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = securitySchemes;

        var apiKeyReference = new OpenApiSecuritySchemeReference("ApiKey", document);

        var securityRequirement = new OpenApiSecurityRequirement
        {
            { apiKeyReference, new List<string>() }
        };

        document.Security?.Add(securityRequirement);

        return Task.CompletedTask;
    });
});

// Controllers
builder.Services.AddControllers(options =>
{
    // Cache profiles for response caching
    options.CacheProfiles.Add("RealTime", new Microsoft.AspNetCore.Mvc.CacheProfile
    {
        Duration = 60,  // 1 minute
        Location = Microsoft.AspNetCore.Mvc.ResponseCacheLocation.Any
    });

    options.CacheProfiles.Add("Analytics", new Microsoft.AspNetCore.Mvc.CacheProfile
    {
        Duration = 300,  // 5 minutes
        Location = Microsoft.AspNetCore.Mvc.ResponseCacheLocation.Any
    });
})
    .AddJsonOptions(options =>
    {
        // System.Text.Json: used for regular JSON serialization (default)
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    })
    .AddNewtonsoftJson(options =>
    {
        // Newtonsoft.Json: required for JsonPatchDocument support
        // Both formatters coexist - ASP.NET Core chooses based on content type and parameter type
        options.SerializerSettings.Converters.Add(new Newtonsoft.Json.Converters.StringEnumConverter());
    });

var app = builder.Build();

// Seed database if --seed flag is provided
if (args.Contains("--seed"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider
        .GetRequiredService<IParcelTrackingDbContext>();
    await DataSeeder.SeedAsync(db);
    Console.WriteLine("Database seeded successfully.");
    return;
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseResponseCaching();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program { }
