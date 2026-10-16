using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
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
    /// Classic or Party for music quizzes. Trivia quizzes are always played as trivia and
    /// party-only quizzes always as party, whatever is asked for.
    /// </summary>
    public LiveGameMode Mode { get; init; } = LiveGameMode.Classic;
}

internal sealed partial class CreateLiveGameCommandHandler(
    IQueryHandler<GetQuizQuery, QuizDto> getQuiz,
    ILiveGameStore store,
    ICurrentUser currentUser,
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

        if (store.CountActiveForHost(hostUserId) >= MaxActiveGamesPerHost)
        {
            return Result.Failure<CreatedLiveGameDto>(LiveGameErrors.TooManyActiveGames);
        }

        var quizResult = await getQuiz.Handle(new GetQuizQuery { Id = command.QuizId }, cancellationToken).ConfigureAwait(false);
        if (quizResult.IsFailure)
        {
            return Result.Failure<CreatedLiveGameDto>(quizResult.ApplicationError);
        }

        var quiz = quizResult.Value;
        if (command.Mode == LiveGameMode.Party && quiz.Kind == nameof(Domain.Enums.QuizKind.Trivia))
        {
            return Result.Failure<CreatedLiveGameDto>(LiveGameErrors.PartyNotForTrivia);
        }

        // Flattened in the same order the host page renders (QuizDto sections/questions are pre-sorted).
        var mode = LiveGameQuestionFactory.ResolveMode(quiz, command.Mode);
        var questionsResult = LiveGameQuestionFactory.Build(quiz, mode);
        if (questionsResult.IsFailure)
        {
            return Result.Failure<CreatedLiveGameDto>(questionsResult.ApplicationError);
        }

        var questions = questionsResult.Value;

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

    [LoggerMessage(Level = LogLevel.Information, Message = "Live game {Code} created for quiz {QuizId} by {HostUserId} ({QuestionCount} questions, {TeamCount} teams, {Mode})")]
    private partial void LogGameCreated(string code, Guid quizId, Guid hostUserId, int questionCount, int teamCount, LiveGameMode mode);
}
