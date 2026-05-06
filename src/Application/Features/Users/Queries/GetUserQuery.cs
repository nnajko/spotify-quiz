using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Queries;

public sealed record GetUserQuery : IQuery<UserDto>
{
    public required Guid Id { get; init; }
}

internal sealed class GetUserQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetUserQuery, UserDto>
{
    public async Task<Result<UserDto>> Handle(GetUserQuery query, CancellationToken cancellationToken = default)
    {
        var user = await context.Users
            .AsNoTracking()
            .Where(x => x.Id == query.Id)
            .Select(x => new UserDto
            {
                Id = x.Id,
                Email = x.Email,
                FirstName = x.FirstName,
                LastName = x.LastName,
                Role = x.Role,
                LanguagePreference = x.LanguagePreference
            })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return user ?? Result.Failure<UserDto>(UserErrors.NotFound);
    }
}