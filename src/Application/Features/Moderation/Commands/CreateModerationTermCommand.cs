using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Moderation.Queries;
using Application.Features.Moderation.Text;

using Domain.Entities;
using Domain.Enums;

using FluentValidation;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Moderation.Commands;

/// <summary>
/// Adds a deny or allow term to the moderation word list. Admin only (enforced at the endpoint).
/// A trailing * matches any word starting with the term; spaces make a phrase.
/// </summary>
public sealed record CreateModerationTermCommand : ICommand<ModerationTermDto>
{
    public required string Term { get; init; }
    public required ModerationTermKind Kind { get; init; }
    public string? Note { get; init; }
}

internal sealed class CreateModerationTermCommandValidator : AbstractValidator<CreateModerationTermCommand>
{
    public CreateModerationTermCommandValidator()
    {
        RuleFor(x => x.Term).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(200);
    }
}

internal sealed class CreateModerationTermCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<CreateModerationTermCommand, ModerationTermDto>
{
    public async Task<Result<ModerationTermDto>> Handle(CreateModerationTermCommand command, CancellationToken cancellationToken = default)
    {
        var term = string.Join(' ', command.Term.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        var words = term.TrimEnd('*').Split(' ').Select(ModerationTextNormalizer.NormalizeTermWord).Where(w => w.Length > 0);
        if (!words.Any())
        {
            return Result.Failure<ModerationTermDto>(ModerationErrors.TermInvalid);
        }

        var upper = term.ToUpperInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF translates ToUpper() to SQL upper()
        var exists = await context.ModerationTerms
            .AnyAsync(t => t.Kind == command.Kind && t.Term.ToUpper() == upper, cancellationToken)
            .ConfigureAwait(false);
#pragma warning restore CA1304, CA1311, CA1862
        if (exists)
        {
            return Result.Failure<ModerationTermDto>(ModerationErrors.TermAlreadyExists);
        }

        var entity = new ModerationTerm
        {
            Term = term,
            Kind = command.Kind,
            Note = string.IsNullOrWhiteSpace(command.Note) ? null : command.Note.Trim()
        };

        context.ModerationTerms.Add(entity);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return ModerationTermMapper.ToDto(entity);
    }
}
