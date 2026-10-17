using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.LiveGames;
using Application.Features.LiveGames.Commands;
using Application.Features.Quizzes.Queries;

using FluentAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.LiveGames;

public sealed class CreateLiveGameCommandHandlerTests
{
    private readonly IQueryHandler<GetQuizQuery, QuizDto> _getQuiz = Substitute.For<IQueryHandler<GetQuizQuery, QuizDto>>();
    private readonly FakeLiveGameStore _store = new();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateLiveGameCommandHandler _handler;
    private readonly Guid _userId = Guid.NewGuid();

    public CreateLiveGameCommandHandlerTests()
    {
        _currentUser.UserId.Returns(_userId);
        _handler = new CreateLiveGameCommandHandler(_getQuiz, _store, _currentUser, new NoRefresh(), TimeProvider.System, NullLogger<CreateLiveGameCommandHandler>.Instance);
    }

    private static QuizDto Quiz(params (string Section, string[] Questions)[] sections) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Party Quiz",
        Description = "d",
        DecisiveQuestion = "Tiebreak?",
        DecisiveAnswer = "7",
        IsPublic = true,
        PublicationStatus = "Approved",
        Sections = sections.Select(s => new SectionDto
        {
            Id = Guid.NewGuid(),
            Title = s.Section,
            Description = string.Empty,
            Questions = s.Questions.Select(q => new QuestionDto
            {
                Id = Guid.NewGuid(),
                SongId = Guid.NewGuid(),
                Question = q,
                Answer = $"{q}-answer",
                Song = new SongDto { Id = Guid.NewGuid(), Identifier = "x", Title = "Song", Artist = "Artist", Album = "A", Year = 2000 }
            }).ToList()
        }).ToList()
    };

    private void QuizReturns(Result<QuizDto> result) =>
        _getQuiz.Handle(Arg.Any<GetQuizQuery>(), Arg.Any<CancellationToken>()).Returns(result);

    [Fact]
    public async Task Handle_CreatesGameWithQuestionsInPlayOrder()
    {
        QuizReturns(Quiz(("One", ["q1", "q2"]), ("Two", ["q3"])));

        var result = await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid(), Teams = ["Red", "Blue"] });

        result.IsSuccess.Should().BeTrue();
        var game = _store.Find(result.Value.Code)!;
        game.IsHostKey(result.Value.HostKey).Should().BeTrue();
        game.HostUserId.Should().Be(_userId);
        game.Questions.Select(q => (q.SectionTitle, q.Question)).Should().Equal(("One", "q1"), ("One", "q2"), ("Two", "q3"));
        game.Teams.Should().Equal("Red", "Blue");
        game.DecisiveQuestion.Should().Be("Tiebreak?");
    }

    [Fact]
    public async Task Handle_PassesRoundsYearsAndExtras()
    {
        var quiz = Quiz(("Empty", []), ("One", ["q1", "q2"]), ("Two", ["q3"]));
        var one = quiz.Sections[1];
        var first = one.Questions[0];
        quiz = quiz with
        {
            Sections =
            [
                quiz.Sections[0],
                one with { Questions = [first with { Song = first.Song! with { Year = 1985, YearVerified = true } }, one.Questions[1]] },
                quiz.Sections[2]
            ]
        };
        QuizReturns(quiz);
        var extras = new LiveGameExtras { GuessYear = true, SpeedBonus = false, DoubleFinal = true };

        var result = await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid(), Extras = extras });

        var game = _store.Find(result.Value.Code)!;
        game.Questions.Select(q => q.SectionIndex).Should().Equal(0, 0, 1);
        game.Questions.Select(q => q.Year).Should().Equal(1985, null, null);
        game.Extras.Should().Be(extras);
        game.FinalRoundStartIndex.Should().Be(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_RecordsWhetherQuizIsPublic(bool isPublic)
    {
        QuizReturns(Quiz(("One", ["q1"])) with { IsPublic = isPublic });

        var result = await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid() });

        _store.Find(result.Value.Code)!.IsPublicQuiz.Should().Be(isPublic);
    }

    [Fact]
    public async Task Handle_Unauthenticated_Fails()
    {
        _currentUser.UserId.Returns((Guid?)null);

        var result = await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid() });

        result.ApplicationError.Should().Be(LiveGameErrors.NotAuthorized);
    }

    [Fact]
    public async Task Handle_QuizNotVisible_PropagatesNotFound()
    {
        QuizReturns(Result.Failure<QuizDto>(QuizErrors.NotFound));

        var result = await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid() });

        result.ApplicationError.Should().Be(QuizErrors.NotFound);
        _store.Count.Should().Be(0);
    }

    [Fact]
    public async Task Handle_QuizWithoutQuestions_Fails()
    {
        QuizReturns(Quiz(("Empty", [])));

        var result = await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid() });

        result.ApplicationError.Should().Be(LiveGameErrors.NoQuestions);
    }

    [Fact]
    public async Task Handle_AtTheGameLimit_ClosesTheHostsOldestGameInsteadOfFailing()
    {
        QuizReturns(Quiz(("One", ["q1"])));
        var codes = new List<string>();
        for (var i = 0; i < CreateLiveGameCommandHandler.MaxActiveGamesPerHost; i++)
        {
            var created = await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid() });
            created.IsSuccess.Should().BeTrue();
            codes.Add(created.Value.Code);
            await Task.Delay(5);
        }

        var result = await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid() });

        result.IsSuccess.Should().BeTrue();
        _store.Find(codes[0]).Should().BeNull("the least recently used game makes room");
        _store.Find(codes[1]).Should().NotBeNull();
        _store.Find(result.Value.Code).Should().NotBeNull();
        _store.CountActiveForHost(_userId).Should().Be(CreateLiveGameCommandHandler.MaxActiveGamesPerHost);
    }

    [Fact]
    public async Task Handle_DoesNotCloseOtherHostsGames()
    {
        QuizReturns(Quiz(("One", ["q1"])));
        var other = await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid() });
        _currentUser.UserId.Returns(Guid.NewGuid());
        for (var i = 0; i <= CreateLiveGameCommandHandler.MaxActiveGamesPerHost; i++)
        {
            (await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid() })).IsSuccess.Should().BeTrue();
        }

        _store.Find(other.Value.Code).Should().NotBeNull();
    }

    [Theory]
    [InlineData("Solo")]
    [InlineData("Red,red")]
    [InlineData("Red,")]
    [InlineData("Red,ThisTeamNameIsMuchTooLongToFit")]
    [InlineData("1,2,3,4,5,6,7,8,9")]
    public void NormalizeTeams_RejectsInvalidTeams(string commaSeparatedTeams)
    {
        CreateLiveGameCommandHandler.NormalizeTeams(commaSeparatedTeams.Split(',')).Should().BeNull();
    }

    [Fact]
    public void NormalizeTeams_TrimsAndAllowsNone()
    {
        CreateLiveGameCommandHandler.NormalizeTeams(null).Should().BeEmpty();
        CreateLiveGameCommandHandler.NormalizeTeams([" Red ", "Blue"]).Should().Equal("Red", "Blue");
    }

    // ──────────────────────────────────────────────
    // "Kör igen": next round on the same game
    // ──────────────────────────────────────────────

    private StartNextRoundCommandHandler NextRoundHandler() =>
        new(_getQuiz, _store, _currentUser, new NoRefresh(), TimeProvider.System, NullLogger<StartNextRoundCommandHandler>.Instance);

    private async Task<CreatedLiveGameDto> CreateFinishedGame()
    {
        QuizReturns(Quiz(("One", ["q1"])));
        var created = (await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid(), Teams = ["Red", "Blue"] }).ConfigureAwait(false)).Value;
        _store.Find(created.Code)!.Finish(DateTimeOffset.UtcNow);
        return created;
    }

    [Fact]
    public async Task NextRound_ByTheHost_KeepsTheGameAndLoadsTheNewQuiz()
    {
        var created = await CreateFinishedGame();
        QuizReturns(Quiz(("Next", ["a", "b"])));

        var result = await NextRoundHandler().Handle(new StartNextRoundCommand { Code = created.Code, HostKey = created.HostKey, QuizId = Guid.NewGuid() });

        result.IsSuccess.Should().BeTrue();
        var game = _store.Find(created.Code)!;
        game.Phase.Should().Be(LiveGamePhase.Ready);
        game.Questions.Should().HaveCount(2);
        game.Teams.Should().Equal("Red", "Blue");
        game.RoundNumber.Should().Be(2);
    }

    [Fact]
    public async Task NextRound_WrongHostKey_IsRejected()
    {
        var created = await CreateFinishedGame();

        var result = await NextRoundHandler().Handle(new StartNextRoundCommand { Code = created.Code, HostKey = "nope", QuizId = Guid.NewGuid() });

        result.ApplicationError.Should().Be(LiveGameErrors.NotAuthorized);
    }

    [Fact]
    public async Task NextRound_AnotherSignedInUserWithTheKey_IsRejected()
    {
        var created = await CreateFinishedGame();
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await NextRoundHandler().Handle(new StartNextRoundCommand { Code = created.Code, HostKey = created.HostKey, QuizId = Guid.NewGuid() });

        result.ApplicationError.Should().Be(LiveGameErrors.NotAuthorized);
    }

    [Fact]
    public async Task NextRound_QuizTheHostCannotSee_FailsAndKeepsTheOldRound()
    {
        var created = await CreateFinishedGame();
        QuizReturns(Result.Failure<QuizDto>(QuizErrors.NotFound));

        var result = await NextRoundHandler().Handle(new StartNextRoundCommand { Code = created.Code, HostKey = created.HostKey, QuizId = Guid.NewGuid() });

        result.ApplicationError.Should().Be(QuizErrors.NotFound);
        _store.Find(created.Code)!.Phase.Should().Be(LiveGamePhase.Finished);
    }

    [Fact]
    public async Task NextRound_BeforeTheGameHasFinished_Fails()
    {
        QuizReturns(Quiz(("One", ["q1"])));
        var created = (await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid() })).Value;

        var result = await NextRoundHandler().Handle(new StartNextRoundCommand { Code = created.Code, HostKey = created.HostKey, QuizId = Guid.NewGuid() });

        result.ApplicationError.Should().Be(LiveGameErrors.InvalidPhase);
    }

    [Fact]
    public async Task NextRound_UnknownGame_IsNotFound()
    {
        var result = await NextRoundHandler().Handle(new StartNextRoundCommand { Code = "ZZZZZZ", HostKey = "x", QuizId = Guid.NewGuid() });

        result.ApplicationError.Should().Be(LiveGameErrors.NotFound);
    }

    private sealed class FakeLiveGameStore : ILiveGameStore
    {
        private readonly Dictionary<string, LiveGame> _games = [];
        private int _next;

        public int Count => _games.Count;

        public LiveGame Create(Func<string, LiveGame> factory)
        {
            var game = factory($"CODE{_next++:00}");
            _games[game.Code] = game;
            return game;
        }

        public LiveGame? Find(string? code) => code is not null && _games.TryGetValue(code, out var game) ? game : null;

        public int CountActiveForHost(Guid hostUserId) =>
            _games.Values.Count(g => g.HostUserId == hostUserId && g.Phase != LiveGamePhase.Finished);

        public void Remove(string code) => _games.Remove(code);

        public IReadOnlyList<LiveGame> All() => [.. _games.Values];

        public IReadOnlyList<LiveGame> RemoveIdle(DateTimeOffset idleSince) => [];
    }

    [Fact]
    public async Task Handle_IgnoresARequestedPartyMode_ForAnOrdinaryMusicQuiz()
    {
        QuizReturns(Quiz(("One", ["q1", "q2"])));

        var result = await _handler.Handle(new CreateLiveGameCommand { QuizId = Guid.NewGuid(), Mode = LiveGameMode.Party });

        result.IsSuccess.Should().BeTrue();
        _store.Find(result.Value.Code)!.Mode.Should().Be(LiveGameMode.Classic);
    }

    private sealed class NoRefresh : IPreviewRefresher
    {
        public Task<IReadOnlyDictionary<Guid, string?>> RefreshExpiringAsync(IReadOnlyCollection<Guid> songIds, TimeSpan validFor, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string?>>(new Dictionary<Guid, string?>());
    }
}
