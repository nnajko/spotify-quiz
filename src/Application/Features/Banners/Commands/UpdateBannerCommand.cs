using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Banners.Commands;

public sealed record UpdateBannerCommand : ICommand<BannerDto>
{
    public required Guid Id { get; init; }
    public required string Text { get; init; }
    public string? LinkUrl { get; init; }
    public string? LinkLabel { get; init; }
}

internal sealed class UpdateBannerCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<UpdateBannerCommand, BannerDto>
{
    public async Task<Result<BannerDto>> Handle(UpdateBannerCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<BannerDto>(UserErrors.NotAuthorized);
        }

        if (string.IsNullOrWhiteSpace(command.Text))
        {
            return Result.Failure<BannerDto>(BannerErrors.TextRequired);
        }

        var banner = await context.Banners
            .FirstOrDefaultAsync(b => b.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (banner is null)
        {
            return Result.Failure<BannerDto>(BannerErrors.NotFound);
        }

        banner.Text = command.Text.Trim();
        banner.LinkUrl = NormalizeOrNull(command.LinkUrl);
        banner.LinkLabel = NormalizeOrNull(command.LinkLabel);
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
