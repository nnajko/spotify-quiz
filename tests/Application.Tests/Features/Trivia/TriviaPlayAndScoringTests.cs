using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.MultipleChoice;
using Application.Features.LiveGames;
using Application.Features.Quizzes.Commands;
using Application.Features.QuizScores.Commands;
using Application.Tests.Features.DailyChallenges;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Trivia;

public sealed class TriviaPlayAndScoringTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();

    public void Dispose() => _context.Dispose();

    private static TriviaQuestion Question(string text, string correct, int order = 0) => new()
    {
        Text = text,
        CorrectAnswer = correct,
        WrongAnswer1 = "Fel 1",
        WrongAnswer2 = "Fel 2",
        WrongAnswer3 = "Fel 3",
        Order = order
    };

    private Quiz AddTriviaQuiz(PublicationStatus status, params Section[] sections)
    {
        var quiz = new Quiz
        {
            Title = "Frågesport",
            Description = "D",
            DecisiveQuestion = "Q",
            DecisiveAnswer = "1",
            OwnerId = Guid.NewGuid(),
            Kind = QuizKind.Trivia,
            Topic = "Sverige",
            PublicationStatus = status,
            Sections = [.. sections]
        };
        _context.Quizzes.Add(quiz);
        _context.SaveChanges();
        return quiz;
    }

    [Fact]
    public async Task SoloScore_TriviaAnswerIsTheChosenOption_OnePointEach_DoubledInTheFinal()
    {
        var q1 = Question("Vilken är Sveriges huvudstad?", "Stockholm");
        var q2 = Question("Vilket år blev Sverige medlem i EU?", "1995");
        var q3 = Question("Hur många landskap har Sverige?", "25");
        var quiz = AddTriviaQuiz(
            PublicationStatus.Approved,
            new Section { Title = "Runda 1", Description = "D", Order = 0, TriviaQuestions = [q1, q2] },
            new Section { Title = "Final", Description = "D", Order = 1, TriviaQuestions = [q3] });

        var user = Substitute.For<ICurrentUser>();
        user.UserId.Returns((Guid?)null);
        var handler = new SubmitQuizScoreCommandHandler(_context, user, new TestTimeProvider(DateTimeOffset.UtcNow));

        var result = await handler.Handle(new SubmitQuizScoreCommand
        {
            QuizId = quiz.Id,
            Answers = new Dictionary<Guid, QuizScoreAnswer>
            {
                [q1.Id] = new() { Answer = "Stockholm" },
                [q2.Id] = new() { Answer = "Fel 1" },
                [q3.Id] = new() { Answer = "25" }
            }
        });

        result.IsSuccess.Should().BeTrue();
        result.Value.Points.Should().Be(1 + 2);
        result.Value.MaxPoints.Should().Be(1 + 1 + 2);
        result.Value.CorrectAnswers.Should().Be(2);
        result.Value.CorrectArtists.Should().Be(0);
    }

    [Fact]
    public void Factory_PlaysATriviaQuizAsTrivia_WithTheSameOptionOrderAsTheQuizPage()
    {
        var question = new QuestionDto
        {
            Id = Guid.NewGuid(),
            SongId = Guid.Empty,
            Question = "Vilken är Sveriges huvudstad?",
            Answer = "Stockholm",
            WrongAnswers = ["Göteborg", "Malmö", "Uppsala"]
        };
        var quiz = TriviaQuizDto(question);

        LiveGameQuestionFactory.ResolveMode(quiz, LiveGameMode.Party).Should().Be(LiveGameMode.Trivia);
        var built = LiveGameQuestionFactory.Build(quiz, LiveGameMode.Trivia);

        built.IsSuccess.Should().BeTrue();
        var choice = built.Value.Single().Choice!;
        choice.Options.Should().Equal(MultipleChoiceRules.Arrange(question.Id, "Stockholm", question.WrongAnswers!).Options);
        choice.CorrectOption.Should().Be("Stockholm");
    }

    [Fact]
    public void Factory_Party_OnlyAsksAboutSongsWithAPreview()
    {
        string[] titles = ["Waterloo", "Take On Me", "Like a Prayer", "Billie Jean", "Livin' on a Prayer", "Jump", "Faith", "Africa"];
        string[] artists = ["ABBA", "a-ha", "Madonna", "Michael Jackson", "Bon Jovi", "Van Halen", "George Michael", "Toto"];
        var questions = titles.Select((title, i) => new QuestionDto
        {
            Id = Guid.NewGuid(),
            SongId = Guid.NewGuid(),
            Question = string.Empty,
            Answer = string.Empty,
            Song = new SongDto
            {
                Id = Guid.NewGuid(),
                Identifier = $"s{i}",
                Title = title,
                Artist = artists[i],
                Album = "A",
                Year = 1985,
                PreviewUrl = i == 0 ? null : $"https://example.com/{i}.mp3"
            }
        }).ToList();
        var quiz = new QuizDto
        {
            Id = Guid.NewGuid(),
            Title = "Party",
            Description = string.Empty,
            DecisiveQuestion = string.Empty,
            DecisiveAnswer = string.Empty,
            PublicationStatus = "Draft",
            IsPartyOnly = true,
            Sections = [new SectionDto { Id = Guid.NewGuid(), Title = "Party", Description = string.Empty, Questions = questions }]
        };

        var built = LiveGameQuestionFactory.Build(quiz, LiveGameQuestionFactory.ResolveMode(quiz, LiveGameMode.Classic));

        built.IsSuccess.Should().BeTrue();
        built.Value.Should().HaveCount(7);
        built.Value.Should().NotContain(q => q.Id == questions[0].Id);
        built.Value.Should().OnlyContain(q => q.Choice != null && q.Prompt != null);
    }

    [Fact]
    public async Task SubmitForApproval_PartyOnlyQuiz_IsRefused()
    {
        var ownerId = Guid.NewGuid();
        var quiz = new Quiz
        {
            Title = "Party",
            Description = string.Empty,
            DecisiveQuestion = string.Empty,
            DecisiveAnswer = string.Empty,
            OwnerId = ownerId,
            IsPartyOnly = true
        };
        _context.Quizzes.Add(quiz);
        await _context.SaveChangesAsync();

        var user = Substitute.For<ICurrentUser>();
        user.UserId.Returns(ownerId);
        user.IsAuthenticated.Returns(true);
        var handler = new SubmitQuizForApprovalCommandHandler(_context, user, Substitute.For<ICacheInvalidationService>());

        var result = await handler.Handle(new SubmitQuizForApprovalCommand { QuizId = quiz.Id });

        result.ApplicationError.Should().Be(PartyErrors.CannotPublish);
    }

    private static QuizDto TriviaQuizDto(params QuestionDto[] questions) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Frågesport",
        Description = string.Empty,
        DecisiveQuestion = "Q",
        DecisiveAnswer = "1",
        PublicationStatus = "Approved",
        Kind = nameof(QuizKind.Trivia),
        Sections = [new SectionDto { Id = Guid.NewGuid(), Title = "Runda 1", Description = string.Empty, Questions = questions }]
    };
}
