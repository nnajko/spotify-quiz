using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Banners.Commands;

public sealed record CreateBannerCommand : ICommand<BannerDto>
{
    public required string Text { get; init; }
    public bool Activate { get; init; }
    public string? LinkUrl { get; init; }
    public string? LinkLabel { get; init; }
}

internal sealed class CreateBannerCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<CreateBannerCommand, BannerDto>
{
    public async Task<Result<BannerDto>> Handle(CreateBannerCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<BannerDto>(UserErrors.NotAuthorized);
        }

        if (string.IsNullOrWhiteSpace(command.Text))
        {
            return Result.Failure<BannerDto>(BannerErrors.TextRequired);
        }

        if (command.Activate)
        {
            // Deactivate any currently active banner first to honour the unique-active invariant.
            var current = await context.Banners
                .Where(b => b.IsActive)
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);

            foreach (var existing in current)
            {
                existing.IsActive = false;
            }
        }

        var banner = new Banner
        {
            Text = command.Text.Trim(),
            IsActive = command.Activate,
            LinkUrl = NormalizeOrNull(command.LinkUrl),
            LinkLabel = NormalizeOrNull(command.LinkLabel)
        };

        context.Banners.Add(banner);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        cacheInvalidation.InvalidateBanner();

        return new BannerDto
        {
            Id = banner.Id,
            Text = banner.Text,
            IsActive = banner.IsActive,
            Created = banner.Created,
            LinkUrl = banner.LinkUrl,
            LinkLabel = banner.LinkLabel
        };
    }

    private static string? NormalizeOrNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
