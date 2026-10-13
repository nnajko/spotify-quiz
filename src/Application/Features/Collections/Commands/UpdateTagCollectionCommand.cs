using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using FluentValidation;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Collections.Commands;

/// <summary>
/// Admin: turns a tag into a featured collection (or back), and sets its titles, intro copy and
/// display order. The collection's URL slug is the tag's slug.
/// </summary>
public sealed record UpdateTagCollectionCommand : ICommand<AdminCollectionDto>
{
    public required Guid TagId { get; init; }
    public required bool IsCollection { get; init; }
    public string? TitleSv { get; init; }
    public string? TitleEn { get; init; }
    public string? IntroSv { get; init; }
    public string? IntroEn { get; init; }
    public int SortOrder { get; init; }
}

internal sealed class UpdateTagCollectionCommandValidator : AbstractValidator<UpdateTagCollectionCommand>
{
    public const int MaxTitleLength = 100;
    public const int MaxIntroLength = 2000;

    public UpdateTagCollectionCommandValidator()
    {
        RuleFor(x => x.TagId).NotEmpty();
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 10_000);

        RuleFor(x => x.TitleSv).MaximumLength(MaxTitleLength);
        RuleFor(x => x.TitleEn).MaximumLength(MaxTitleLength);
        RuleFor(x => x.IntroSv).MaximumLength(MaxIntroLength);
        RuleFor(x => x.IntroEn).MaximumLength(MaxIntroLength);

        // A featured collection needs real copy in both languages: the page is server-rendered
        // for search engines and an empty title/intro would be a thin page.
        When(x => x.IsCollection, () =>
        {
            RuleFor(x => x.TitleSv).NotEmpty().WithMessage("Swedish title is required for a collection.");
            RuleFor(x => x.TitleEn).NotEmpty().WithMessage("English title is required for a collection.");
            RuleFor(x => x.IntroSv).NotEmpty().WithMessage("Swedish intro is required for a collection.");
            RuleFor(x => x.IntroEn).NotEmpty().WithMessage("English intro is required for a collection.");
        });
    }
}

internal sealed class UpdateTagCollectionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheService cacheService
) : ICommandHandler<UpdateTagCollectionCommand, AdminCollectionDto>
{
    public async Task<Result<AdminCollectionDto>> Handle(
        UpdateTagCollectionCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<AdminCollectionDto>(UserErrors.NotAuthorized);
        }

        var tag = await context.Tags
            .FirstOrDefaultAsync(t => t.Id == command.TagId, cancellationToken)
            .ConfigureAwait(false);
        if (tag is null)
        {
            return Result.Failure<AdminCollectionDto>(TagErrors.NotFound);
        }

        tag.IsCollection = command.IsCollection;
        tag.CollectionTitleSv = Normalize(command.TitleSv);
        tag.CollectionTitleEn = Normalize(command.TitleEn);
        tag.CollectionIntroSv = Normalize(command.IntroSv);
        tag.CollectionIntroEn = Normalize(command.IntroEn);
        tag.CollectionSortOrder = command.SortOrder;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        cacheService.RemoveByPrefix(CollectionCacheKeys.Prefix);

        var quizCount = await context.Quizzes
            .CountAsync(
                q => q.PublicationStatus == Domain.Enums.PublicationStatus.Approved && q.Tags.Any(t => t.Id == tag.Id),
                cancellationToken)
            .ConfigureAwait(false);

        return new AdminCollectionDto
        {
            TagId = tag.Id,
            Slug = tag.Slug,
            Name = tag.Name,
            IsActive = tag.IsActive,
            IsCollection = tag.IsCollection,
            TitleSv = tag.CollectionTitleSv,
            TitleEn = tag.CollectionTitleEn,
            IntroSv = tag.CollectionIntroSv,
            IntroEn = tag.CollectionIntroEn,
            SortOrder = tag.CollectionSortOrder,
            QuizCount = quizCount
        };
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
