using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Queries;

public sealed record GetMyUsernameQuery : IQuery<UsernameDto>;

internal sealed class GetMyUsernameQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetMyUsernameQuery, UsernameDto>
{
    public async Task<Result<UsernameDto>> Handle(GetMyUsernameQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<UsernameDto>(UserErrors.Unauthorized);
        }

        var username = await context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Username)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return new UsernameDto { Username = username };
    }
}
