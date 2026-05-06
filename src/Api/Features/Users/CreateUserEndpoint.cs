using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.Users;

public sealed class CreateUserRequest
{
    public required string Email { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required string Password { get; init; }

    /// <summary>
    /// Honeypot field for bot detection. Should be empty for legitimate requests.
    /// </summary>
    public string? Website { get; init; }
}

public sealed class CreateUserEndpoint : ICarterModule
{
    public const string ModuleName = "CreateUser";

    // Rate limit: 5 registration attempts per IP per hour
    private const int MaxRegistrationsPerHour = 5;
    private const int RateLimitWindowMinutes = 60;
    private const string RateLimitKey = "register";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users",
                async (
                    CreateUserRequest request,
                    HttpContext httpContext,
                    IRateLimitService rateLimitService,
                    ICommandHandler<CreateUserCommand, UserDto> commandHandler
                ) =>
                {
                    // Get client IP for rate limiting
                    var clientIp = GetClientIp(httpContext);

                    // Honeypot check - if filled, it's likely a bot
                    // Return success to not reveal the honeypot detection
                    if (!string.IsNullOrEmpty(request.Website))
                    {
                        return Results.Ok(new UserDto
                        {
                            Id = Guid.NewGuid(),
                            Email = request.Email,
                            FirstName = request.FirstName,
                            LastName = request.LastName,
                            Role = Domain.Enums.UserRole.User,
                            LanguagePreference = "sv"
                        });
                    }

                    // Check rate limit before processing
                    if (rateLimitService.IsRateLimited(RateLimitKey, clientIp, MaxRegistrationsPerHour, RateLimitWindowMinutes))
                    {
                        return Results.BadRequest(UserErrors.RegistrationRateLimited);
                    }

                    var command = new CreateUserCommand
                    {
                        Email = request.Email,
                        FirstName = request.FirstName,
                        LastName = request.LastName,
                        Password = request.Password
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    if (result.IsFailure)
                    {
                        return Results.BadRequest(result.ApplicationError);
                    }

                    // Record successful registration for rate limiting
                    rateLimitService.RecordRequest(RateLimitKey, clientIp);

                    return Results.Ok(result.Value);
                })
            .WithTags(Tags.Users)
            .Produces<UserDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous()
            .WithName(ModuleName);
    }

    private static string GetClientIp(HttpContext httpContext)
    {
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        // Check for forwarded IP (when behind a reverse proxy)
        if (httpContext.Request.Headers.TryGetValue("X-Forwarded-For", out var forwardedFor))
        {
            var forwardedIp = forwardedFor.FirstOrDefault()?.Split(',').FirstOrDefault()?.Trim();
            if (!string.IsNullOrEmpty(forwardedIp))
            {
                clientIp = forwardedIp;
            }
        }

        return clientIp;
    }
}