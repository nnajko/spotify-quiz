using System.Collections.ObjectModel;

using Application.Features.Quizzes.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Quizzes.Queries;

/// <summary>"Slumpa ett quiz" on the play page.</summary>
public sealed class GetRandomPublicQuizQueryTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private int _songNumber;

    public void Dispose() => _context.Dispose();

    private GetRandomPublicQuizQueryHandler Handler() => new(_context);

    private Quiz AddQuiz(
        string title,
        QuizKind kind = QuizKind.Music,
        PublicationStatus status = PublicationStatus.Approved,
        int songs = 4,
        int withPreview = 4,
        bool partyOnly = false,
        int ratingCount = 0,
        double? ratingAverage = null)
    {
        var questions = Enumerable.Range(0, songs).Select(i =>
        {
            var n = ++_songNumber;
            var song = new Song
            {
                Identifier = $"track{n}",
                Title = $"Låt {n}",
                Artist = $"Artist {n}",
                Year = 1990,
                PreviewUrl = i < withPreview ? $"https://p.scdn.co/{n}.mp3" : null
            };
            _context.Songs.Add(song);
            return new Question { SongId = song.Id, SongQuestion = "Fråga", SongAnswer = "Svar", Order = i };
        }).ToList();

        var quiz = new Quiz
        {
            Title = title,
            Description = "Beskrivning",
            DecisiveQuestion = "Fråga",
            DecisiveAnswer = "Svar",
            Kind = kind,
            PublicationStatus = status,
            IsPartyOnly = partyOnly,
            RatingCount = ratingCount,
            RatingAverage = ratingAverage,
            Sections = new Collection<Section>
            {
                new() { Title = "Omgång 1", Description = string.Empty, Questions = new Collection<Question>(questions) }
            }
        };
        _context.Quizzes.Add(quiz);
        _context.SaveChanges();
        return quiz;
    }

    [Fact]
    public async Task Returns_only_approved_public_quizzes_of_the_requested_kind()
    {
        var music = AddQuiz("Musik");
        AddQuiz("Utkast", status: PublicationStatus.Draft);
        AddQuiz("Party", partyOnly: true);
        var trivia = AddQuiz("Frågesport", kind: QuizKind.Trivia, songs: 0, withPreview: 0);

        for (var i = 0; i < 5; i++)
        {
            (await Handler().Handle(new GetRandomPublicQuizQuery(QuizKind.Music))).Value.QuizId.Should().Be(music.Id);
            (await Handler().Handle(new GetRandomPublicQuizQuery(QuizKind.Trivia))).Value.QuizId.Should().Be(trivia.Id);
        }
    }

    [Fact]
    public async Task Prefers_a_music_quiz_where_most_songs_have_previews()
    {
        AddQuiz("Inga smakprov", songs: 4, withPreview: 1);
        var playable = AddQuiz("Smakprov", songs: 4, withPreview: 4);

        for (var i = 0; i < 5; i++)
        {
            (await Handler().Handle(new GetRandomPublicQuizQuery(QuizKind.Music))).Value.QuizId.Should().Be(playable.Id);
        }
    }

    [Fact]
    public async Task Falls_back_to_the_quiz_with_the_most_previews()
    {
        AddQuiz("Inga", songs: 4, withPreview: 0);
        var best = AddQuiz("Några", songs: 4, withPreview: 2);

        var result = await Handler().Handle(new GetRandomPublicQuizQuery(QuizKind.Music));

        result.Value.QuizId.Should().Be(best.Id);
    }

    [Fact]
    public async Task Skips_quizzes_players_rated_poorly()
    {
        AddQuiz("Dålig", ratingCount: 5, ratingAverage: 2.1);
        var good = AddQuiz("Bra", ratingCount: 5, ratingAverage: 4.2);

        for (var i = 0; i < 5; i++)
        {
            (await Handler().Handle(new GetRandomPublicQuizQuery(QuizKind.Music))).Value.QuizId.Should().Be(good.Id);
        }
    }

    [Fact]
    public async Task Returns_not_found_when_there_is_nothing_to_play()
    {
        AddQuiz("Utkast", status: PublicationStatus.Draft);

        var result = await Handler().Handle(new GetRandomPublicQuizQuery(QuizKind.Music));

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(QuizErrors.NotFound);
    }
}
