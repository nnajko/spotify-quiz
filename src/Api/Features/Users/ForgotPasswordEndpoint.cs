using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class ForgotPasswordRequest
{
    public required string Email { get; init; }
}

public sealed class ForgotPasswordEndpoint : ICarterModule
{
    public const string ModuleName = "ForgotPassword";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users/forgot-password",
                async (
                    ForgotPasswordRequest request,
                    HttpContext httpContext,
                    ICommandHandler<ForgotPasswordCommand> commandHandler
                ) =>
                {
                    var clientIp = GetClientIp(httpContext);

                    var command = new ForgotPasswordCommand
                    {
                        Email = request.Email,
                        ClientIp = clientIp
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    // Always return OK to not reveal if the email exists
                    return Results.Ok(new { message = "If an account with that email exists, a password reset link has been sent." });
                })
            .WithTags(Tags.Users)
            .Produces(StatusCodes.Status200OK)
            .AllowAnonymous()
            .WithName(ModuleName);
    }

    private static string GetClientIp(HttpContext httpContext)
    {
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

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