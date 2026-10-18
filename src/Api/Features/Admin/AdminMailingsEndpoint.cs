using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Mailings;

using Carter;

using Domain.Enums;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.Admin;

public sealed class SaveMailingRequest
{
    public required string Name { get; init; }
    public required string Subject { get; init; }
    public string? Preheader { get; init; }
    public required string Body { get; init; }
    public required string Audience { get; init; }
    public bool GrantBonusCredit { get; init; }
}

public sealed class PreviewMailingRequest
{
    public string? Subject { get; init; }
    public string? Preheader { get; init; }
    public string? Body { get; init; }
}

/// <summary>Admin mailings ("Utskick"): drafts, preview, test send, sending and its status.</summary>
public sealed class AdminMailingsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/mailings")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapGet("", async (IQueryHandler<GetMailingsQuery, IReadOnlyList<MailingSummaryDto>> handler, CancellationToken ct) =>
                ToResult(await handler.Handle(new GetMailingsQuery(), ct).ConfigureAwait(false)))
            .Produces<IReadOnlyList<MailingSummaryDto>>()
            .WithName("AdminGetMailings");

        group.MapGet("{id:guid}", async (Guid id, IQueryHandler<GetMailingQuery, MailingDetailDto> handler, CancellationToken ct) =>
                ToResult(await handler.Handle(new GetMailingQuery(id), ct).ConfigureAwait(false)))
            .Produces<MailingDetailDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName("AdminGetMailing");

        group.MapPost("", async (SaveMailingRequest request, ICommandHandler<SaveMailingCommand, Guid> handler, CancellationToken ct) =>
            {
                if (!TryAudience(request.Audience, out var audience))
                {
                    return Results.BadRequest(MailingErrors.InvalidAudience);
                }

                var result = await handler.Handle(ToCommand(null, request, audience), ct).ConfigureAwait(false);
                return result.IsFailure ? Results.BadRequest(result.ApplicationError) : Results.Ok(new { id = result.Value });
            })
            .WithName("AdminCreateMailing");

        group.MapPut("{id:guid}", async (Guid id, SaveMailingRequest request, ICommandHandler<SaveMailingCommand, Guid> handler, CancellationToken ct) =>
            {
                if (!TryAudience(request.Audience, out var audience))
                {
                    return Results.BadRequest(MailingErrors.InvalidAudience);
                }

                var result = await handler.Handle(ToCommand(id, request, audience), ct).ConfigureAwait(false);
                return result.IsFailure ? Error(result.ApplicationError) : Results.Ok(new { id = result.Value });
            })
            .WithName("AdminUpdateMailing");

        group.MapDelete("{id:guid}", async (Guid id, ICommandHandler<DeleteMailingCommand> handler, CancellationToken ct) =>
            {
                var result = await handler.Handle(new DeleteMailingCommand(id), ct).ConfigureAwait(false);
                return result.IsFailure ? Error(result.ApplicationError) : Results.NoContent();
            })
            .WithName("AdminDeleteMailing");

        group.MapPost("preview", async (PreviewMailingRequest request, IQueryHandler<PreviewMailingQuery, MailingPreviewDto> handler, CancellationToken ct) =>
                ToResult(await handler.Handle(new PreviewMailingQuery(request.Subject ?? string.Empty, request.Preheader ?? string.Empty, request.Body ?? string.Empty), ct).ConfigureAwait(false)))
            .Produces<MailingPreviewDto>()
            .WithName("AdminPreviewMailing");

        group.MapGet("audience-count", async (string? audience, IQueryHandler<CountMailingAudienceQuery, MailingAudienceCountDto> handler, CancellationToken ct) =>
            {
                if (!TryAudience(audience, out var parsed))
                {
                    return Results.BadRequest(MailingErrors.InvalidAudience);
                }

                return ToResult(await handler.Handle(new CountMailingAudienceQuery(parsed), ct).ConfigureAwait(false));
            })
            .Produces<MailingAudienceCountDto>()
            .WithName("AdminCountMailingAudience");

        group.MapPost("{id:guid}/test", async (Guid id, ICommandHandler<SendMailingTestCommand> handler, CancellationToken ct) =>
            {
                var result = await handler.Handle(new SendMailingTestCommand(id), ct).ConfigureAwait(false);
                return result.IsFailure ? Error(result.ApplicationError) : Results.NoContent();
            })
            .WithName("AdminSendMailingTest");

        group.MapPost("{id:guid}/start", async (Guid id, ICommandHandler<StartMailingCommand, int> handler, CancellationToken ct) =>
            {
                var result = await handler.Handle(new StartMailingCommand(id), ct).ConfigureAwait(false);
                return result.IsFailure ? Error(result.ApplicationError) : Results.Ok(new { recipients = result.Value });
            })
            .WithName("AdminStartMailing");

        foreach (var (route, action) in new[] { ("pause", MailingStateAction.Pause), ("resume", MailingStateAction.Resume), ("cancel", MailingStateAction.Cancel) })
        {
            group.MapPost($"{{id:guid}}/{route}", async (Guid id, ICommandHandler<ChangeMailingStateCommand> handler, CancellationToken ct) =>
                {
                    var result = await handler.Handle(new ChangeMailingStateCommand(id, action), ct).ConfigureAwait(false);
                    return result.IsFailure ? Error(result.ApplicationError) : Results.NoContent();
                })
                .WithName($"AdminMailing{action}");
        }

        group.MapPost("{id:guid}/retry-failed", async (Guid id, ICommandHandler<RetryFailedMailingRecipientsCommand, int> handler, CancellationToken ct) =>
            {
                var result = await handler.Handle(new RetryFailedMailingRecipientsCommand(id), ct).ConfigureAwait(false);
                return result.IsFailure ? Error(result.ApplicationError) : Results.Ok(new { retried = result.Value });
            })
            .WithName("AdminRetryMailingFailures");
    }

    private static SaveMailingCommand ToCommand(Guid? id, SaveMailingRequest request, MailingAudience audience) => new()
    {
        Id = id,
        Name = request.Name,
        Subject = request.Subject,
        Preheader = request.Preheader ?? string.Empty,
        Body = request.Body,
        Audience = audience,
        GrantBonusCredit = request.GrantBonusCredit
    };

    private static bool TryAudience(string? value, out MailingAudience audience) =>
        Enum.TryParse(value, ignoreCase: true, out audience) && Enum.IsDefined(audience) && !int.TryParse(value, out _);

    private static IResult ToResult<T>(Result<T> result) =>
        result.IsFailure ? Error(result.ApplicationError) : Results.Ok(result.Value);

    private static IResult Error(ApplicationError error) =>
        error == MailingErrors.NotFound ? Results.NotFound(error) : Results.BadRequest(error);
}
