using System.IO.Compression;
using System.Net;
using System.Text.Json.Serialization;

using Api.Common.Extensions;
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
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Serilog;

var builder = WebApplication.CreateBuilder(args);

// The API only takes small JSON bodies (largest: Stripe webhooks and quiz edits), so cap request
// bodies well below Kestrel's 30 MB default to limit memory abuse.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 1024 * 1024);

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

// Phone multiplayer (Api/Features/LiveGames/GameHub). Enums as strings, like the REST API.
builder.Services.AddSignalR()
    .AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddHostedService<Api.Features.LiveGames.LiveGameTimerService>();

// nginx sits in front of the API in production. Take the client IP from X-Forwarded-For, but only
// when the request comes from loopback or a private network (nginx on the host reaches the
// container via the Docker bridge). ForwardLimit = 1 uses the entry nginx appended, so a value a
// client puts in the header itself is ignored.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("127.0.0.0/8"));
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.16.0.0/12"));
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("192.168.0.0/16"));
    options.KnownProxies.Add(IPAddress.IPv6Loopback);
});

// Rate limiter for anonymous endpoints that do non-trivial work (e.g. /api/quick-song/random
// which runs ORDER BY RANDOM()). Per-IP fixed-window — generous enough for human play, hostile
// to scripted enumeration of the song catalog.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("anonymous-public", httpContext =>
    {
        var ip = httpContext.GetClientIp();
        return System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ip,
            factory: _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });

    // Public quiz listing: unsearched pages are cached and also fetched server-side by the
    // frontend (one shared IP for all visitors), so only limit uncached search requests.
    options.AddPolicy("public-search", httpContext =>
    {
        if (string.IsNullOrWhiteSpace(httpContext.Request.Query["search"]))
        {
            return System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("unsearched");
        }

        return System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.GetClientIp(),
            factory: _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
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
    // Optimal: SmallestSize costs a lot of CPU per response for a few percent smaller JSON.
    options.Level = CompressionLevel.Optimal;
});

var app = builder.Build();

app.UseForwardedHeaders();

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

app.UseMiddleware<SecurityHeadersMiddleware>();

app.UseMiddleware<RequestLogContextMiddleware>();

app.UseSerilogRequestLogging();

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<LastSeenMiddleware>();
app.UseRateLimiter();

app.MapCarter();
app.MapHub<Api.Features.LiveGames.GameHub>(Api.Features.LiveGames.GameHub.Path);

await app.RunAsync().ConfigureAwait(false);