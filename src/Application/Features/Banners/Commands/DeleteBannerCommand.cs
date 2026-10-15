using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Banners.Commands;

public sealed record DeleteBannerCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteBannerCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<DeleteBannerCommand>
{
    public async Task<Result> Handle(DeleteBannerCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure(UserErrors.NotAuthorized);
        }

        var banner = await context.Banners
            .FirstOrDefaultAsync(b => b.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (banner is null)
        {
            return Result.Failure(BannerErrors.NotFound);
        }

        context.Banners.Remove(banner);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        cacheInvalidation.InvalidateBanner();

        return Result.Success();
    }
}
