using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Contact.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Contact;

public sealed class SendContactMessageRequest
{
    public required string Email { get; init; }
    public required string Message { get; init; }
    public string? Website { get; init; }
}

public sealed class SendContactMessageEndpoint : ICarterModule
{
    public const string ModuleName = "SendContactMessage";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/contact",
                async (
                    SendContactMessageRequest request,
                    HttpContext httpContext,
                    ICommandHandler<SendContactMessageCommand> commandHandler
                ) =>
                {
                    // Get client IP for rate limiting
                    var clientIp = httpContext.Connection.RemoteIpAddress?.ToString();

                    // Check for forwarded IP (when behind a reverse proxy)
                    if (httpContext.Request.Headers.TryGetValue("X-Forwarded-For", out var forwardedFor))
                    {
                        var forwardedIp = forwardedFor.FirstOrDefault()?.Split(',').FirstOrDefault()?.Trim();
                        if (!string.IsNullOrEmpty(forwardedIp))
                        {
                            clientIp = forwardedIp;
                        }
                    }

                    var command = new SendContactMessageCommand
                    {
                        Email = request.Email,
                        Message = request.Message,
                        Website = request.Website,
                        ClientIp = clientIp
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Contact)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .AllowAnonymous()
            .WithName(ModuleName);
    }
}
