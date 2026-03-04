using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using ParcelTracking.Api.Authentication;
using ParcelTracking.Api.ExceptionHandlers;
using ParcelTracking.Api.HealthChecks;
using ParcelTracking.Api.Middleware;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.Services;
using ParcelTracking.Infrastructure.Data;
using ParcelTracking.Infrastructure.Localization;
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
builder.Services.AddScoped<ITimeZoneResolver, SimpleTimeZoneResolver>();

// Response Caching
builder.Services.AddResponseCaching();

// Problem Details (RFC 7807)
builder.Services.AddProblemDetails();

// Global Exception Handlers (commented out - kept for demonstration purposes)
// These are replaced with explicit try-catch blocks in controllers for better consistency.
// See InvalidStatusTransitionExceptionHandler.cs and TerminalStateExceptionHandler.cs for details.
// builder.Services.AddExceptionHandler<InvalidStatusTransitionExceptionHandler>();
// builder.Services.AddExceptionHandler<TerminalStateExceptionHandler>();

// Health Checks
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "ready" });

// CORS
builder.Services.AddCors(options =>
{
    if (builder.Environment.IsDevelopment())
    {
        options.AddDefaultPolicy(policy =>
        {
            policy.AllowAnyOrigin()
                  .AllowAnyMethod()
                  .AllowAnyHeader();
        });
    }
    else
    {
        options.AddDefaultPolicy(policy =>
        {
            policy.WithOrigins("https://parceltracking.example.com", "https://app.parceltracking.example.com")
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        });
    }
});

// Rate Limiting (disabled in development/test for convenience)
if (!builder.Environment.IsDevelopment())
{
    builder.Services.AddRateLimiter(options =>
    {
        options.AddPolicy("PerClient", context =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 100,
                    Window = TimeSpan.FromMinutes(1)
                }));

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        options.OnRejected = async (context, ct) =>
        {
            context.HttpContext.Response.ContentType = "application/json";
            await context.HttpContext.Response.WriteAsJsonAsync(new
            {
                title = "Too Many Requests",
                status = 429,
                detail = "Rate limit exceeded. Try again later."
            }, ct);
        };
    });
}

// Authentication
builder.Services.AddAuthentication("ApiKey")
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
        "ApiKey", options => { });

builder.Services.AddAuthorization();

// API Versioning
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new Asp.Versioning.ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
    options.ApiVersionReader = new Asp.Versioning.UrlSegmentApiVersionReader();
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});

// OpenAPI document for v1
builder.Services.AddOpenApi("v1", options =>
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
    options.CacheProfiles.Add("RealTime", new CacheProfile
    {
        Duration = 60,  // 1 minute
        Location = ResponseCacheLocation.Any
    });

    options.CacheProfiles.Add("Analytics", new CacheProfile
    {
        Duration = 300,  // 5 minutes
        Location = ResponseCacheLocation.Any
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
    app.MapOpenApi("/openapi/v1.json");
    app.MapScalarApiReference(options =>
    {
        options.WithTitle("Parcel Tracking API v1")
               .WithTheme(ScalarTheme.Purple)
               .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient);
    });
}

app.UseMiddleware<RequestLoggingMiddleware>();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseCors();

if (!app.Environment.IsDevelopment())
{
    app.UseRateLimiter();
}

app.UseResponseCaching();

app.UseAuthentication();
app.UseAuthorization();

// Health check endpoints
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
}).DisableRateLimiting();

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).DisableRateLimiting();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";

        var response = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration.TotalMilliseconds
            }),
            totalDuration = report.TotalDuration.TotalMilliseconds
        };

        await context.Response.WriteAsJsonAsync(response);
    }
}).DisableRateLimiting();

if (app.Environment.IsDevelopment())
{
    app.MapControllers();
}
else
{
    app.MapControllers().RequireRateLimiting("PerClient");
}

app.Run();

public partial class Program { }
