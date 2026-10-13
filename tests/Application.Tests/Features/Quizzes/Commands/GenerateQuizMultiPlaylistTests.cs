using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Quizzes.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using FluentValidation.TestHelper;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Quizzes.Commands;

public sealed class GenerateQuizMultiPlaylistTests : IDisposable
{
    private const string PlaylistA = "AAAAAAAAAAAAAAAAAAAAAA";
    private const string PlaylistB = "BBBBBBBBBBBBBBBBBBBBBB";
    private const string PlaylistC = "CCCCCCCCCCCCCCCCCCCCCC";

    private static readonly string[] ExpectedTitles = ["Rock", "Pop", "Disco"];
    private static readonly int[] ExpectedRoundSizes = [4, 3, 3];

    private readonly MockDbContext _context;
    private readonly IJobTrigger _jobTrigger;
    private readonly ICreditService _creditService;
    private readonly ISpotifyApiService _spotifyApiService;
    private readonly GenerateQuizCommandHandler _handler;
    private readonly Guid _userId = Guid.NewGuid();

    public GenerateQuizMultiPlaylistTests()
    {
        _context = MockDbContext.Create();
        _jobTrigger = Substitute.For<IJobTrigger>();
        _creditService = Substitute.For<ICreditService>();
        _spotifyApiService = Substitute.For<ISpotifyApiService>();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns(_userId);
        currentUser.IsAuthenticated.Returns(true);

        var previewLookupService = Substitute.For<IPreviewLookupService>();
        previewLookupService
            .LookupPreviewUrlAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<string?>(null));

        _creditService.CanGenerateQuizAsync(_userId, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _creditService.UseCreditAsync(_userId, Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => Result.Success(new Credit { UserId = _userId, ExpiresAt = DateTimeOffset.UtcNow.AddYears(2), Source = "test" }));
        _creditService.GetMaxSongsPerQuizAsync(_userId, Arg.Any<CancellationToken>())
            .Returns(QuizSongLimits.FreeTierMax);

        // Any requested track resolves to a Track with that identifier.
        _spotifyApiService.GetTracksAsync(Arg.Any<IReadOnlyList<string>>())
            .Returns(call => Result.Success<IReadOnlyList<Track>>(
                [.. call.Arg<IReadOnlyList<string>>().Select(id => new Track { Identifier = id, Title = id, Artist = "Artist", Album = "Album", Year = 2000 })]));

        _jobTrigger.TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("job-key");

        _handler = new GenerateQuizCommandHandler(
            _context, _jobTrigger, currentUser, _creditService, _spotifyApiService, previewLookupService,
            Substitute.For<IJobStatusService>());
    }

    private void SetupPlaylist(string id, string name, int trackCount, string prefix)
    {
        _spotifyApiService.GetPlaylistTracksAsync(id).Returns(Result.Success<IReadOnlyList<Track>>(
            [.. Enumerable.Range(1, trackCount).Select(i => new Track { Identifier = $"{prefix}{i}", Title = $"{prefix}{i}", Artist = "Artist", Album = "Album", Year = 2000 })]));
        _spotifyApiService.GetPlaylistNameAsync(id).Returns(Result.Success(name));
    }

    private static string Url(string id) => $"https://open.spotify.com/playlist/{id}";

    [Fact]
    public async Task Handle_WithThreePlaylists_SplitsFreeTierBudgetIntoOneRoundPerPlaylist()
    {
        SetupPlaylist(PlaylistA, "Rock", 20, "a");
        SetupPlaylist(PlaylistB, "Pop", 20, "b");
        SetupPlaylist(PlaylistC, "Disco", 20, "c");

        var result = await _handler.Handle(new GenerateQuizCommand
        {
            PlaylistUrls = [Url(PlaylistA), Url(PlaylistB), Url(PlaylistC)]
        });

        result.IsSuccess.Should().BeTrue();
        await _jobTrigger.Received(1).TriggerUpdateSongsAndGenerateQuizJob(
            Arg.Any<Guid>(),
            Arg.Is<Guid[]>(ids => ids.Length == QuizSongLimits.FreeTierMax),
            _userId,
            Arg.Is<QuizRound[]?>(rounds =>
                rounds != null &&
                rounds.Select(r => r.Title).SequenceEqual(ExpectedTitles) &&
                rounds.Select(r => r.SongIds.Count).SequenceEqual(ExpectedRoundSizes)), Arg.Any<QuizStyle>(), Arg.Any<string?>());
        // One credit, as for any other quiz.
        await _creditService.Received(1).UseCreditAsync(_userId, Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithTheSamePlaylistTwice_TreatsItAsASinglePlaylist()
    {
        SetupPlaylist(PlaylistA, "Rock", 5, "a");
        SetupPlaylist(PlaylistB, "Pop", 5, "b");

        var result = await _handler.Handle(new GenerateQuizCommand
        {
            PlaylistUrls = [Url(PlaylistA), $"spotify:playlist:{PlaylistA}", Url(PlaylistB)]
        });

        result.IsSuccess.Should().BeTrue();
        await _spotifyApiService.Received(1).GetPlaylistTracksAsync(PlaylistA);
        await _jobTrigger.Received(1).TriggerUpdateSongsAndGenerateQuizJob(
            Arg.Any<Guid>(), Arg.Any<Guid[]>(), _userId,
            Arg.Is<QuizRound[]?>(rounds => rounds != null && rounds.Length == 2), Arg.Any<QuizStyle>(), Arg.Any<string?>());
    }

    [Fact]
    public async Task Handle_WhenAnyPlaylistUrlIsInvalid_FailsBeforeCallingSpotify()
    {
        var result = await _handler.Handle(new GenerateQuizCommand
        {
            PlaylistUrls = [Url(PlaylistA), "https://example.com/not-a-playlist"]
        });

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(SpotifyErrors.InvalidPlaylistUrl);
        await _spotifyApiService.DidNotReceiveWithAnyArgs().GetPlaylistTracksAsync(default!);
        await _creditService.DidNotReceiveWithAnyArgs().UseCreditAsync(default, default, default, default);
    }

    [Fact]
    public async Task Handle_WhenPlaylistNameLookupFails_UsesNumberedRoundTitle()
    {
        SetupPlaylist(PlaylistA, "Rock", 5, "a");
        SetupPlaylist(PlaylistB, "Pop", 5, "b");
        _spotifyApiService.GetPlaylistNameAsync(PlaylistB).Returns(Result.Failure<string>(SpotifyErrors.InvalidResponse));

        var result = await _handler.Handle(new GenerateQuizCommand { PlaylistUrls = [Url(PlaylistA), Url(PlaylistB)] });

        result.IsSuccess.Should().BeTrue();
        await _jobTrigger.Received(1).TriggerUpdateSongsAndGenerateQuizJob(
            Arg.Any<Guid>(), Arg.Any<Guid[]>(), _userId,
            Arg.Is<QuizRound[]?>(rounds => rounds != null && rounds[1].Title == "Omgång 2"), Arg.Any<QuizStyle>(), Arg.Any<string?>());
    }

    [Fact]
    public async Task Handle_WhenASecondPlaylistOnlyRepeatsSongs_ReturnsInsufficientSongs()
    {
        SetupPlaylist(PlaylistA, "Rock", 5, "a");
        SetupPlaylist(PlaylistB, "Rock again", 5, "a");

        var result = await _handler.Handle(new GenerateQuizCommand { PlaylistUrls = [Url(PlaylistA), Url(PlaylistB)] });

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(QuizErrors.InsufficientSongs);
    }

    [Fact]
    public void Validator_RejectsMoreThanThreePlaylists()
    {
        var validator = new GenerateQuizCommandValidator();

        validator.TestValidate(new GenerateQuizCommand
        {
            PlaylistUrls = [Url(PlaylistA), Url(PlaylistB), Url(PlaylistC), Url("DDDDDDDDDDDDDDDDDDDDDD")]
        }).IsValid.Should().BeFalse();

        validator.TestValidate(new GenerateQuizCommand
        {
            PlaylistUrls = [Url(PlaylistA), Url(PlaylistB), Url(PlaylistC)]
        }).ShouldNotHaveAnyValidationErrors();
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
