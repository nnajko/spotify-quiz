using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.Users;

public sealed class GoogleLoginRequest
{
    /// <summary>The ID token ("credential") from Google Identity Services.</summary>
    public required string Credential { get; init; }
}

public sealed class GoogleSignInConfigResponse
{
    public required bool Enabled { get; init; }
    public string? ClientId { get; init; }
}

public sealed class GoogleSignInEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Public config so the frontend knows whether to render the Google button.
        // The OAuth client ID is not a secret (it is embedded in every Google sign-in page).
        app.MapGet("api/users/google/config", (IGoogleTokenValidator googleTokenValidator) =>
                Results.Ok(new GoogleSignInConfigResponse
                {
                    Enabled = googleTokenValidator.IsEnabled,
                    ClientId = googleTokenValidator.ClientId
                }))
            .WithTags(Tags.Users)
            .Produces<GoogleSignInConfigResponse>()
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("GetGoogleSignInConfig");

        app.MapPost("api/users/google-login", async (
                GoogleLoginRequest request,
                HttpContext httpContext,
                ICommandHandler<GoogleLoginCommand, Token> commandHandler) =>
            {
                var command = new GoogleLoginCommand
                {
                    IdToken = request.Credential,
                    Language = GetLanguage(httpContext)
                };

                var result = await commandHandler.Handle(command).ConfigureAwait(false);

                if (result.IsFailure)
                {
                    return result.ApplicationError == UserErrors.GoogleSignInDisabled
                        ? Results.NotFound(result.ApplicationError)
                        : Results.BadRequest(result.ApplicationError);
                }

                return Results.Ok(new TokenResponse
                {
                    AccessToken = result.Value.AccessToken,
                    RefreshToken = result.Value.RefreshToken
                });
            })
            .WithTags(Tags.Users)
            .Produces<TokenResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("GoogleLogin");
    }

    private static string GetLanguage(HttpContext httpContext)
    {
        var acceptLanguage = httpContext.Request.Headers.AcceptLanguage.ToString();
        return acceptLanguage.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "sv";
    }
}
