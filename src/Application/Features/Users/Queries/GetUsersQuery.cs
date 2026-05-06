using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Users.Queries;

public sealed record GetUsersQuery : IQuery<IReadOnlyList<UserDto>>;

internal sealed class GetUsersQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetUsersQuery, IReadOnlyList<UserDto>>
{
    public async Task<Result<IReadOnlyList<UserDto>>> Handle(GetUsersQuery query, CancellationToken cancellationToken = default)
    {
        var users = await context.Users
            .AsNoTracking()
            .Select(x => new UserDto
            {
                Id = x.Id,
                Email = x.Email,
                FirstName = x.FirstName,
                LastName = x.LastName,
                Role = x.Role,
                LanguagePreference = x.LanguagePreference
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return users;
    }
}