using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Moderation.Text;

using Domain.Enums;

using FluentValidation;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Moderation.Commands;

/// <summary>
/// Runs a piece of text through the word list (no AI), so admins can test terms and the allowlist.
/// Admin only (enforced at the endpoint).
/// </summary>
public sealed record CheckModerationTextCommand : ICommand<IReadOnlyList<ModerationWordListHitDto>>
{
    public required string Text { get; init; }
}

internal sealed class CheckModerationTextCommandValidator : AbstractValidator<CheckModerationTextCommand>
{
    public CheckModerationTextCommandValidator()
    {
        RuleFor(x => x.Text).NotEmpty().MaximumLength(5000);
    }
}

internal sealed class CheckModerationTextCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<CheckModerationTextCommand, IReadOnlyList<ModerationWordListHitDto>>
{
    public async Task<Result<IReadOnlyList<ModerationWordListHitDto>>> Handle(CheckModerationTextCommand command, CancellationToken cancellationToken = default)
    {
        var terms = await context.ModerationTerms
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var matcher = new WordListMatcher(
            ModerationWordLists.Deny.Concat(terms.Where(t => t.Kind == ModerationTermKind.Deny).Select(t => new ModerationTermEntry(t.Term, "custom"))),
            ModerationWordLists.Allow.Concat(terms.Where(t => t.Kind == ModerationTermKind.Allow).Select(t => new ModerationTermEntry(t.Term, "allow"))));

        IReadOnlyList<ModerationWordListHitDto> hits = matcher
            .FindHits([new ModerationField("text", command.Text)])
            .Select(h => new ModerationWordListHitDto
            {
                Term = h.Term,
                Category = h.Category,
                Field = h.Field,
                Snippet = h.Snippet,
                Matched = h.Matched,
                InSongMetadata = h.InSongMetadata
            })
            .ToList();

        return Result.Success(hits);
    }
}
