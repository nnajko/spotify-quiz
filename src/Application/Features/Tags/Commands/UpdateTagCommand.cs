using System.Text.RegularExpressions;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Tags.Commands;

public sealed record UpdateTagCommand : ICommand<TagDto>
{
    public required Guid Id { get; init; }
    public required string Slug { get; init; }
    public required string Name { get; init; }
    public required bool IsActive { get; init; }
}

internal sealed partial class UpdateTagCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheService cacheService
) : ICommandHandler<UpdateTagCommand, TagDto>
{
    [GeneratedRegex(@"^[a-z0-9-]{1,50}$")]
    private static partial Regex SlugRegex();

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Lowercase normalization for slug/username canonicalization")]
    public async Task<Result<TagDto>> Handle(UpdateTagCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<TagDto>(UserErrors.NotAuthorized);
        }

        var slug = command.Slug.Trim().ToLowerInvariant();
        if (!SlugRegex().IsMatch(slug))
        {
            return Result.Failure<TagDto>(TagErrors.InvalidSlug);
        }

        var name = command.Name.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return Result.Failure<TagDto>(TagErrors.NameRequired);
        }

        var tag = await context.Tags.FirstOrDefaultAsync(t => t.Id == command.Id, cancellationToken).ConfigureAwait(false);
        if (tag is null)
        {
            return Result.Failure<TagDto>(TagErrors.NotFound);
        }

        if (slug != tag.Slug)
        {
            var slugTaken = await context.Tags.AnyAsync(t => t.Slug == slug && t.Id != command.Id, cancellationToken).ConfigureAwait(false);
            if (slugTaken)
            {
                return Result.Failure<TagDto>(TagErrors.SlugTaken);
            }
        }

        tag.Slug = slug;
        tag.Name = name;
        tag.IsActive = command.IsActive;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        // Collections are tags; their cached pages show the tag's slug and active state.
        cacheService.RemoveByPrefix(Collections.CollectionCacheKeys.Prefix);

        return new TagDto { Id = tag.Id, Slug = tag.Slug, Name = tag.Name, IsActive = tag.IsActive };
    }
}
