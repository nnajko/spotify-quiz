using System.Text.RegularExpressions;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Tags.Commands;

public sealed record CreateTagCommand : ICommand<TagDto>
{
    public required string Slug { get; init; }
    public required string Name { get; init; }
    public bool IsActive { get; init; } = true;
}

internal sealed partial class CreateTagCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : ICommandHandler<CreateTagCommand, TagDto>
{
    [GeneratedRegex(@"^[a-z0-9-]{1,50}$")]
    private static partial Regex SlugRegex();

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Slugs are intentionally lowercase for URL canonicalization")]
    public async Task<Result<TagDto>> Handle(CreateTagCommand command, CancellationToken cancellationToken = default)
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

        var slugTaken = await context.Tags.AnyAsync(t => t.Slug == slug, cancellationToken).ConfigureAwait(false);
        if (slugTaken)
        {
            return Result.Failure<TagDto>(TagErrors.SlugTaken);
        }

        var tag = new Tag { Slug = slug, Name = name, IsActive = command.IsActive };
        context.Tags.Add(tag);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new TagDto { Id = tag.Id, Slug = tag.Slug, Name = tag.Name, IsActive = tag.IsActive };
    }
}
