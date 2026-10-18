using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users;

/// <summary>Optional service emails the user can turn off under Inställningar.</summary>
public sealed record EmailPreferencesDto
{
    /// <summary>Email me when a quiz I created is ready (only sent when I've left the site).</summary>
    public required bool QuizReady { get; init; }

    /// <summary>News and offers from Quizlas (admin mailings).</summary>
    public required bool News { get; init; }
}

public sealed record GetEmailPreferencesQuery : IQuery<EmailPreferencesDto>;

public sealed record UpdateEmailPreferencesCommand : ICommand
{
    public required bool QuizReady { get; init; }

    /// <summary>Null leaves the news preference unchanged (older clients).</summary>
    public bool? News { get; init; }
}

internal sealed class GetEmailPreferencesQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetEmailPreferencesQuery, EmailPreferencesDto>
{
    public async Task<Result<EmailPreferencesDto>> Handle(GetEmailPreferencesQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<EmailPreferencesDto>(UserErrors.NotAuthorized);
        }

        var preferences = await context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new EmailPreferencesDto { QuizReady = u.QuizReadyEmails, News = u.NewsEmails })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return preferences ?? Result.Failure<EmailPreferencesDto>(UserErrors.NotFound);
    }
}

internal sealed class UpdateEmailPreferencesCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : ICommandHandler<UpdateEmailPreferencesCommand>
{
    public async Task<Result> Handle(UpdateEmailPreferencesCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure(UserErrors.NotAuthorized);
        }

        var user = await context.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        user.QuizReadyEmails = command.QuizReady;
        if (command.News is { } news)
        {
            user.NewsEmails = news;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
