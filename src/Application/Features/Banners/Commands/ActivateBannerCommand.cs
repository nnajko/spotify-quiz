using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Banners.Commands;

/// <summary>
/// Activate the given banner and deactivate all others. Pass null to deactivate the current active banner without activating another.
/// </summary>
public sealed record ActivateBannerCommand : ICommand<BannerDto?>
{
    public Guid? Id { get; init; }
}

internal sealed class ActivateBannerCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<ActivateBannerCommand, BannerDto?>
{
    public async Task<Result<BannerDto?>> Handle(ActivateBannerCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<BannerDto?>(UserErrors.NotAuthorized);
        }

        var allActive = await context.Banners
            .Where(b => b.IsActive)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var existing in allActive)
        {
            existing.IsActive = false;
        }

        if (command.Id is null)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            cacheInvalidation.InvalidateBanner();
            return Result.Success<BannerDto?>(null);
        }

        var target = await context.Banners
            .FirstOrDefaultAsync(b => b.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (target is null)
        {
            return Result.Failure<BannerDto?>(BannerErrors.NotFound);
        }

        target.IsActive = true;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        cacheInvalidation.InvalidateBanner();

        return Result.Success<BannerDto?>(new BannerDto
        {
            Id = target.Id,
            Text = target.Text,
            IsActive = target.IsActive,
            Created = target.Created,
            LinkUrl = target.LinkUrl,
            LinkLabel = target.LinkLabel
        });
    }
}
