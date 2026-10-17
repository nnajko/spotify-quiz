using Application.Common.Interfaces;
using Application.Features.LiveGames;
using Application.Features.LiveGames.MyGames;
using Application.Features.TvDisplay;

using FluentAssertions;

using Infrastructure.Services.LiveGames;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.LiveGames;

/// <summary>"Pågående spel": the host's unfinished games, resuming on another device, and ending them.</summary>
public sealed class MyLiveGamesTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 18, 20, 0, 0, TimeSpan.Zero);

    private static readonly LiveGameQuestion[] Questions =
    [
        new(Guid.NewGuid(), "Section A", "Which year?", "1985", "The Cure", "Close to Me")
    ];

    private readonly InMemoryLiveGameStore _store = new();
    private readonly ITvScreenStore _tvStore = Substitute.For<ITvScreenStore>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly Guid _me = Guid.NewGuid();
    private readonly Guid _someoneElse = Guid.NewGuid();

    public MyLiveGamesTests()
    {
        _currentUser.UserId.Returns(_me);
    }

    private LiveGame AddGame(Guid host, string title = "Quiz", DateTimeOffset? at = null) =>
        _store.Create(code => new LiveGame(code, Guid.NewGuid(), title, host, Questions, null, null, [], at ?? T0));

    private GetMyLiveGamesQueryHandler ListHandler() => new(_store, _tvStore, _currentUser);

    [Fact]
    public async Task List_ReturnsOnlyMyUnfinishedGames_NewestFirst()
    {
        var older = AddGame(_me, "Old", T0);
        var newer = AddGame(_me, "New", T0.AddMinutes(5));
        var finished = AddGame(_me, "Done");
        finished.Finish(T0);
        AddGame(_someoneElse, "Not mine");

        var result = await ListHandler().Handle(new GetMyLiveGamesQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(g => g.Code).Should().Equal(newer.Code, older.Code);
    }

    [Fact]
    public async Task List_ReportsAPairedTv()
    {
        var game = AddGame(_me);
        _tvStore.FindByGame(game.Code).Returns(new TvScreen(Guid.NewGuid(), "conn", T0));

        var result = await ListHandler().Handle(new GetMyLiveGamesQuery());

        result.Value.Single().TvPaired.Should().BeTrue();
    }

    [Fact]
    public async Task List_WhenSignedOut_Fails()
    {
        _currentUser.UserId.Returns((Guid?)null);

        var result = await ListHandler().Handle(new GetMyLiveGamesQuery());

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task HostAccess_ReturnsTheKeyOnlyToTheOwner()
    {
        var mine = AddGame(_me);
        var theirs = AddGame(_someoneElse);
        var handler = new GetLiveGameHostAccessQueryHandler(_store, _currentUser);

        var own = await handler.Handle(new GetLiveGameHostAccessQuery { Code = mine.Code });
        var other = await handler.Handle(new GetLiveGameHostAccessQuery { Code = theirs.Code });

        own.IsSuccess.Should().BeTrue();
        own.Value.HostKey.Should().Be(mine.HostKey);
        own.Value.QuizId.Should().Be(mine.QuizId);
        other.ApplicationError.Should().Be(LiveGameErrors.NotFound, "another host's game looks like it doesn't exist");
    }

    [Fact]
    public async Task HostAccess_ForAFinishedGame_IsNotFound()
    {
        var game = AddGame(_me);
        game.Finish(T0);

        var result = await new GetLiveGameHostAccessQueryHandler(_store, _currentUser)
            .Handle(new GetLiveGameHostAccessQuery { Code = game.Code });

        result.ApplicationError.Should().Be(LiveGameErrors.NotFound);
    }

    [Fact]
    public async Task End_FinishesMyGame_ButNotSomeoneElses()
    {
        var mine = AddGame(_me);
        var theirs = AddGame(_someoneElse);
        var handler = new EndMyLiveGameCommandHandler(_store, _currentUser, TimeProvider.System);

        (await handler.Handle(new EndMyLiveGameCommand { Code = mine.Code })).IsSuccess.Should().BeTrue();
        var other = await handler.Handle(new EndMyLiveGameCommand { Code = theirs.Code });

        mine.Phase.Should().Be(LiveGamePhase.Finished);
        other.ApplicationError.Should().Be(LiveGameErrors.NotFound);
        theirs.Phase.Should().NotBe(LiveGamePhase.Finished);
    }
}
