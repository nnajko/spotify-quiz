using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.Previews;
using Application.Features.Quizzes.Queries;

using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.LiveGames.Commands;

/// <summary>
/// Creates a phone-multiplayer game for a quiz the current user is allowed to see
/// (approved quizzes, own quizzes, or any quiz for admins - same rules as <see cref="GetQuizQuery"/>).
/// </summary>
public sealed record CreateLiveGameCommand : ICommand<CreatedLiveGameDto>
{
    public required Guid QuizId { get; init; }

    /// <summary>Optional team names. Empty or null means individual play.</summary>
    public IReadOnlyList<string>? Teams { get; init; }

    /// <summary>Game extras. Null means all extras on.</summary>
    public LiveGameExtras? Extras { get; init; }

    /// <summary>
    /// Ignored: the quiz decides how it's played (see <see cref="LiveGameQuestionFactory.ResolveMode"/>).
    /// Kept so older clients that still send a mode keep working.
    /// </summary>
    public LiveGameMode? Mode { get; init; }
}

internal sealed partial class CreateLiveGameCommandHandler(
    IQueryHandler<GetQuizQuery, QuizDto> getQuiz,
    ILiveGameStore store,
    ICurrentUser currentUser,
    IPreviewRefresher previewRefresher,
    TimeProvider timeProvider,
    ILogger<CreateLiveGameCommandHandler> logger
) : ICommandHandler<CreateLiveGameCommand, CreatedLiveGameDto>
{
    internal const int MaxActiveGamesPerHost = 3;

    public async Task<Result<CreatedLiveGameDto>> Handle(CreateLiveGameCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } hostUserId)
        {
            return Result.Failure<CreatedLiveGameDto>(LiveGameErrors.NotAuthorized);
        }

        var teams = NormalizeTeams(command.Teams);
        if (teams is null)
        {
            return Result.Failure<CreatedLiveGameDto>(LiveGameErrors.InvalidTeams);
        }

        var quizResult = await getQuiz.Handle(new GetQuizQuery { Id = command.QuizId }, cancellationToken).ConfigureAwait(false);
        if (quizResult.IsFailure)
        {
            return Result.Failure<CreatedLiveGameDto>(quizResult.ApplicationError);
        }

        // Some stored preview links (Deezer) expire; swap them for fresh ones before the game starts
        var quiz = await QuizPreviewRefresh
            .ApplyAsync(quizResult.Value, previewRefresher, timeProvider.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        // Flattened in the same order the host page renders (QuizDto sections/questions are pre-sorted).
        var mode = LiveGameQuestionFactory.ResolveMode(quiz);
        var questionsResult = LiveGameQuestionFactory.Build(quiz, mode);
        if (questionsResult.IsFailure)
        {
            return Result.Failure<CreatedLiveGameDto>(questionsResult.ApplicationError);
        }

        var questions = questionsResult.Value;

        // Hosts often leave a lobby without ending it (going back, starting another quiz). Instead of
        // blocking them, a new game closes their least recently used unfinished games so each host
        // still has at most MaxActiveGamesPerHost running at a time.
        CloseOldestGames(hostUserId);

        var now = DateTimeOffset.UtcNow;
        var game = store.Create(code => new LiveGame(
            code,
            quiz.Id,
            quiz.Title,
            hostUserId,
            questions,
            quiz.DecisiveQuestion,
            quiz.DecisiveAnswer,
            teams,
            now,
            quiz.IsPublic,
            command.Extras,
            mode));

        LogGameCreated(game.Code, quiz.Id, hostUserId, questions.Count, teams.Count, mode);

        return new CreatedLiveGameDto { Code = game.Code, HostKey = game.HostKey };
    }

    private void CloseOldestGames(Guid hostUserId)
    {
        var active = store.All()
            .Where(g => g.HostUserId == hostUserId && g.Phase != LiveGamePhase.Finished)
            .OrderBy(g => g.LastActivityAt)
            .ToList();

        for (var i = 0; i <= active.Count - MaxActiveGamesPerHost; i++)
        {
            store.Remove(active[i].Code);
            LogGameReplaced(active[i].Code, hostUserId);
        }
    }

    /// <summary>Returns trimmed, unique team names, an empty list for no teams, or null if invalid.</summary>
    internal static List<string>? NormalizeTeams(IReadOnlyList<string>? teams)
    {
        if (teams is null || teams.Count == 0)
        {
            return [];
        }

        var names = teams.Select(t => t?.Trim() ?? string.Empty).ToList();
        var valid = names.Count is >= 2 and <= LiveGame.MaxTeams
            && names.All(n => n.Length is > 0 and <= LiveGame.MaxTeamNameLength)
            && names.Distinct(StringComparer.OrdinalIgnoreCase).Count() == names.Count;

        return valid ? names : null;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Live game {Code} closed to make room for a new game by {HostUserId}")]
    private partial void LogGameReplaced(string code, Guid hostUserId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Live game {Code} created for quiz {QuizId} by {HostUserId} ({QuestionCount} questions, {TeamCount} teams, {Mode})")]
    private partial void LogGameCreated(string code, Guid quizId, Guid hostUserId, int questionCount, int teamCount, LiveGameMode mode);
}
