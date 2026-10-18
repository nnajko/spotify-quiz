using Api.Common.Constants;
using Api.Common.Extensions;

using Application.Abstractions.Messaging;
using Application.Features.Contact.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Contact;

public sealed class SendFeedbackRequest
{
    public string? Message { get; init; }
    public int? Rating { get; init; }
    public string? Email { get; init; }
    public string? PagePath { get; init; }
    public string? DeviceKind { get; init; }
    public string? Website { get; init; }
}

/// <summary>"Tyck till": anonymous or signed-in feedback, stored with the contact messages.</summary>
public sealed class SendFeedbackEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/feedback",
                async (
                    SendFeedbackRequest request,
                    HttpContext httpContext,
                    ICommandHandler<SendFeedbackCommand> commandHandler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = new SendFeedbackCommand
                    {
                        Message = request.Message,
                        Rating = request.Rating,
                        Email = request.Email,
                        PagePath = request.PagePath,
                        DeviceKind = request.DeviceKind,
                        Website = request.Website,
                        ClientIp = httpContext.GetClientIp()
                    };

                    var result = await commandHandler.Handle(command, cancellationToken).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Contact)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("SendFeedback");
    }
}
