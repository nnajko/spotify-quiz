using System.IO.Compression;
using System.Text.Json.Serialization;

using Api.Infrastructure;
using Api.Services;

using Application;
using Application.Behaviors;
using Application.Common.Interfaces;

using Carter;

using FluentValidation;

using Infrastructure;
using Infrastructure.Infrastructure;
using Infrastructure.Options;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.ResponseCompression;

using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
    configuration.ReadFrom.Configuration(context.Configuration));

// Apply migrations BEFORE registering services that depend on the database (like Quartz)
builder.ApplyMigrations();

builder.Services.AddValidatorsFromAssembly(typeof(Program).Assembly, includeInternalTypes: true);

builder.AddApplication();
builder.AddInfrastructure();

builder.Services.AddScoped<ICurrentUser, CurrentUser>();

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGenWithAuth();

builder.Services.AddHttpContextAccessor();

builder.Services.AddCarter();

// Rate limiter for anonymous endpoints that do non-trivial work (e.g. /api/quick-song/random
// which runs ORDER BY RANDOM()). Per-IP fixed-window — generous enough for human play, hostile
// to scripted enumeration of the song catalog.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("anonymous-public", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ip,
            factory: _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Admin", policy => policy.RequireRole("Admin"));
});
builder.Services
    .ConfigureOptions<ConfigureJwtBearerOptions>()
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    // Use null naming policy to preserve original enum names (e.g., "User", "Admin" instead of "user", "admin")
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Response compression
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.SmallestSize;
});

var app = builder.Build();

await app.SeedDatabaseAsync().ConfigureAwait(false);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors(CorsOptions.PolicyName);

app.UseResponseCompression();

app.UseHttpsRedirection();

app.UseMiddleware<RequestLogContextMiddleware>();

app.UseSerilogRequestLogging();

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<LastSeenMiddleware>();
app.UseRateLimiter();

app.MapCarter();

await app.RunAsync().ConfigureAwait(false);