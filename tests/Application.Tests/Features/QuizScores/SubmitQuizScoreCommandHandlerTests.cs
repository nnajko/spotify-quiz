using Application.Common.Interfaces;
using Application.Features.QuizScores.Commands;
using Application.Features.QuizScores.Queries;
using Application.Tests.Features.DailyChallenges;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.QuizScores;

public sealed class SubmitQuizScoreCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly TestTimeProvider _time = new(new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly Quiz _quiz;
    private readonly Question _q1;
    private readonly Question _q2;

    public SubmitQuizScoreCommandHandlerTests()
    {
        var song1 = new Song { Identifier = "s1", Artist = "The Beatles", Title = "Help" };
        var song2 = new Song { Identifier = "s2", Artist = "ABBA", Title = "Waterloo" };
        _q1 = new Question { SongId = song1.Id, SongQuestion = "Year?", SongAnswer = "1965" };
        _q2 = new Question { SongId = song2.Id, SongQuestion = "Contest?", SongAnswer = "Eurovision" };
        var section = new Section { Title = "S", Description = "D", Questions = [_q1, _q2] };
        _quiz = NewQuiz(PublicationStatus.Approved, section);

        _context.Songs.AddRange(song1, song2);
        _context.Quizzes.Add(_quiz);
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    private static Quiz NewQuiz(PublicationStatus status, params Section[] sections) => new()
    {
        Title = "Quiz",
        Description = "Description",
        DecisiveQuestion = "Q",
        DecisiveAnswer = "A",
        OwnerId = Guid.NewGuid(),
        PublicationStatus = status,
        Sections = [.. sections]
    };

    private SubmitQuizScoreCommandHandler Handler(Guid? userId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.UserId.Returns(userId);
        return new SubmitQuizScoreCommandHandler(_context, user, _time);
    }

    private SubmitQuizScoreCommand Command(params (Guid Id, string? Answer, string? Artist)[] answers) => new()
    {
        QuizId = _quiz.Id,
        Answers = answers.ToDictionary(a => a.Id, a => new QuizScoreAnswer { Answer = a.Answer, Artist = a.Artist })
    };

    [Fact]
    public async Task Handle_ScoresLikeTheResultsPage()
    {
        var result = await Handler(null).Handle(Command(
            (_q1.Id, " 1965 ", "beatles"), // both points (fuzzy artist, trimmed exact answer)
            (_q2.Id, "eurovision song contest", "Abba"))); // artist only

        result.IsSuccess.Should().BeTrue();
        result.Value.CorrectAnswers.Should().Be(1);
        result.Value.CorrectArtists.Should().Be(2);
        result.Value.Points.Should().Be(3);
        result.Value.MaxPoints.Should().Be(4);
        result.Value.Listed.Should().BeFalse();
        _context.QuizScores.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_DoublesTheFinalRoundAndScoresYearsSeparately()
    {
        var verified = new Song { Identifier = "v1", Artist = "Robyn", Title = "Dancing On My Own", Year = 2010, IsOriginalReleaseVerified = true, IsYearReliable = true };
        var unverified = new Song { Identifier = "u1", Artist = "Kent", Title = "Musik non stop", Year = 2002 };
        var round1 = new Question { SongId = unverified.Id, SongQuestion = "Q1", SongAnswer = "a1" };
        var final = new Question { SongId = verified.Id, SongQuestion = "Q2", SongAnswer = "a2" };
        var quiz = NewQuiz(
            PublicationStatus.Approved,
            new Section { Title = "Round 1", Description = "D", Order = 0, Questions = [round1] },
            new Section { Title = "Final", Description = "D", Order = 1, Questions = [final] });
        _context.Songs.AddRange(verified, unverified);
        _context.Quizzes.Add(quiz);
        await _context.SaveChangesAsync();

        var result = await Handler(null).Handle(new SubmitQuizScoreCommand
        {
            QuizId = quiz.Id,
            Answers = new Dictionary<Guid, QuizScoreAnswer>
            {
                [round1.Id] = new() { Answer = "a1", Artist = "Kent", Year = 2002 },
                [final.Id] = new() { Answer = "wrong", Artist = "Robyn", Year = 2011 }
            }
        });

        result.Value.Points.Should().Be(2 + (1 * 2), "the final round counts double");
        result.Value.MaxPoints.Should().Be(2 + (2 * 2));
        result.Value.YearPoints.Should().Be(2 * 2, "within two years in the doubled final; the unchecked year has no step");
        result.Value.MaxYearPoints.Should().Be(3 * 2);
    }

    [Fact]
    public async Task Handle_RejectsAnswersForQuestionsOutsideTheQuiz()
    {
        var result = await Handler(null).Handle(Command((Guid.NewGuid(), "x", "y")));

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(QuizScoreErrors.UnknownQuestion);
    }

    [Fact]
    public async Task Handle_WhenQuizNotApproved_ReturnsNotFound()
    {
        var draft = NewQuiz(PublicationStatus.Draft);
        _context.Quizzes.Add(draft);
        await _context.SaveChangesAsync();

        var result = await Handler(null).Handle(new SubmitQuizScoreCommand { QuizId = draft.Id, Answers = new Dictionary<Guid, QuizScoreAnswer>() });

        result.ApplicationError.Should().Be(QuizErrors.NotFound);
    }

    [Fact]
    public async Task Handle_LoggedIn_KeepsBestScoreAndRanksPlayers()
    {
        var alice = new User { Email = "a@x.se", PasswordHash = "h", FirstName = "Alice", LastName = "andersson" };
        var bob = new User { Email = "b@x.se", PasswordHash = "h", FirstName = "Bob", LastName = "B", Username = "bobban" };
        _context.Users.AddRange(alice, bob);
        await _context.SaveChangesAsync();

        var aliceFirst = await Handler(alice.Id).Handle(Command((_q1.Id, "1965", "Beatles"), (_q2.Id, "Eurovision", "ABBA")));
        var aliceWorse = await Handler(alice.Id).Handle(Command((_q1.Id, "1965", null)));
        var bobResult = await Handler(bob.Id).Handle(Command((_q1.Id, "1965", "Beatles")));

        aliceFirst.Value.IsPersonalBest.Should().BeTrue();
        aliceFirst.Value.Rank.Should().Be(1);
        aliceWorse.Value.IsPersonalBest.Should().BeFalse();
        bobResult.Value.Rank.Should().Be(2);

        var aliceRow = _context.QuizScores.Single(s => s.UserId == alice.Id);
        aliceRow.Points.Should().Be(4);
        aliceRow.Plays.Should().Be(2);

        var viewer = Substitute.For<ICurrentUser>();
        viewer.UserId.Returns(bob.Id);
        var board = await new GetQuizLeaderboardQueryHandler(_context, viewer).Handle(new GetQuizLeaderboardQuery(_quiz.Id));

        board.Value.TotalPlayers.Should().Be(2);
        board.Value.Entries.Select(e => e.DisplayName).Should().Equal("Alice A.", "bobban");
        board.Value.Entries.Select(e => e.Rank).Should().Equal(1, 2);
        board.Value.Me!.DisplayName.Should().Be("bobban");
        board.Value.Me.IsCurrentUser.Should().BeTrue();
    }
}
