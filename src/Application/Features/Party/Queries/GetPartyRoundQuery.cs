using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.Previews;
using Application.Features.LiveGames;
using Application.Features.Quizzes.Queries;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Party.Queries;

/// <summary>
/// A party (party-only quiz) as a solo round (multiple choice), for replaying it on your own.
/// Visible to the same people as the quiz itself (<see cref="GetQuizQuery"/>: parties are private,
/// so the owner and admins). Other quizzes aren't played as party. Solo party scores stay in the
/// browser; they aren't leaderboard scores.
/// </summary>
public sealed record GetPartyRoundQuery : IQuery<PartyRoundDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class GetPartyRoundQueryHandler(
    IQueryHandler<GetQuizQuery, QuizDto> getQuiz,
    IPreviewRefresher previewRefresher,
    TimeProvider timeProvider
) : IQueryHandler<GetPartyRoundQuery, PartyRoundDto>
{
    public async Task<Result<PartyRoundDto>> Handle(GetPartyRoundQuery query, CancellationToken cancellationToken = default)
    {
        var quizResult = await getQuiz.Handle(new GetQuizQuery { Id = query.QuizId }, cancellationToken).ConfigureAwait(false);
        if (quizResult.IsFailure)
        {
            return Result.Failure<PartyRoundDto>(quizResult.ApplicationError);
        }

        if (LiveGameQuestionFactory.ResolveMode(quizResult.Value) != LiveGameMode.Party)
        {
            return Result.Failure<PartyRoundDto>(PartyErrors.NotAParty);
        }

        var quiz = await QuizPreviewRefresh
            .ApplyAsync(quizResult.Value, previewRefresher, timeProvider.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        var built = LiveGameQuestionFactory.Build(quiz, LiveGameMode.Party);
        if (built.IsFailure)
        {
            return Result.Failure<PartyRoundDto>(built.ApplicationError);
        }

        var songsByQuestion = quiz.Sections
            .SelectMany(s => s.Questions)
            .Where(q => q.Song is not null)
            .ToDictionary(q => q.Id, q => q.Song!);

        return new PartyRoundDto
        {
            QuizId = quiz.Id,
            Title = quiz.Title,
            Questions = [.. built.Value.Select(q =>
            {
                var song = songsByQuestion[q.Id];
                return new PartyRoundQuestionDto
                {
                    QuestionId = q.Id,
                    SectionTitle = q.SectionTitle,
                    SectionIndex = q.SectionIndex,
                    Prompt = q.Prompt!.Value.ToString(),
                    Options = q.Choice!.Options,
                    CorrectIndex = q.Choice.CorrectIndex,
                    SongTitle = song.Title,
                    Artist = song.Artist,
                    PreviewUrl = song.PreviewUrl,
                    SpotifyId = song.Identifier
                };
            })]
        };
    }
}
