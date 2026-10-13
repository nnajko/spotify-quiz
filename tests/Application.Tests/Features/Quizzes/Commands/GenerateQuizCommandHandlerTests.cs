using System.Collections.ObjectModel;

using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Quizzes.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Quizzes.Commands;

public sealed class GenerateQuizCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly IJobTrigger _jobTrigger;
    private readonly ICurrentUser _currentUser;
    private readonly ICreditService _creditService;
    private readonly ISpotifyApiService _spotifyApiService;
    private readonly IPreviewLookupService _previewLookupService;
    private readonly IJobStatusService _jobStatusService;
    private readonly GenerateQuizCommandHandler _handler;

    public GenerateQuizCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _jobTrigger = Substitute.For<IJobTrigger>();
        _currentUser = Substitute.For<ICurrentUser>();
        _creditService = Substitute.For<ICreditService>();
        _spotifyApiService = Substitute.For<ISpotifyApiService>();
        _previewLookupService = Substitute.For<IPreviewLookupService>();
        _previewLookupService
            .LookupPreviewUrlAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<string?>(null));
        _jobStatusService = Substitute.For<IJobStatusService>();

        var userId = Guid.NewGuid();
        _currentUser.UserId.Returns(userId);
        _currentUser.IsAuthenticated.Returns(true);

        // Default: user can generate quiz (has credits and no rate limit)
        _creditService.CanGenerateQuizAsync(userId, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _creditService.UseCreditAsync(userId, Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => Result.Success(new Credit
            {
                UserId = userId,
                ExpiresAt = DateTimeOffset.UtcNow.AddYears(2),
                Source = "test"
            }));
        // Default: paid-tier cap (the free-tier limit is exercised in dedicated tests)
        _creditService.GetMaxSongsPerQuizAsync(userId, Arg.Any<CancellationToken>())
            .Returns(QuizSongLimits.PaidTierMax);

        _handler = new GenerateQuizCommandHandler(_context, _jobTrigger, _currentUser, _creditService, _spotifyApiService, _previewLookupService, _jobStatusService);
    }

    [Fact]
    public async Task Handle_WhenPlaylistUrlProvided_ResolvesTracksAndTriggersJob()
    {
        // Arrange — 22-char playlist ID per Spotify spec
        const string playlistId = "37i9dQZF1DXcBWIGoYBM5M";
        var command = new GenerateQuizCommand
        {
            PlaylistUrl = $"https://open.spotify.com/playlist/{playlistId}"
        };

        var tracks = new[]
        {
            new Track { Identifier = "track-id-1", Title = "T1", Artist = "A1", Album = "Al1", Year = 2020 },
            new Track { Identifier = "track-id-2", Title = "T2", Artist = "A2", Album = "Al2", Year = 2021 }
        };
        _spotifyApiService.GetPlaylistTracksAsync(playlistId)
            .Returns(Result.Success<IReadOnlyList<Track>>(tracks));
        _spotifyApiService.GetTracksAsync(Arg.Any<IReadOnlyList<string>>())
            .Returns(Result.Success<IReadOnlyList<Track>>(tracks));
        _jobTrigger.TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("job-key");

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Identifier.Should().Be("job-key");
        await _spotifyApiService.Received(1).GetPlaylistTracksAsync(playlistId);
        // The playlist id is stored on the quiz so songs can later be swapped from the same playlist.
        await _jobTrigger.Received(1).TriggerUpdateSongsAndGenerateQuizJob(
            Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), playlistId);
    }

    [Fact]
    public async Task Handle_WhenPlaylistIsLargerThanTheCap_PrefersSongsWithPreviews()
    {
        // 12 songs with a Spotify preview and 3 without. A 10-song quiz checks a buffer of
        // ceil(10 x 1.5) = 15, i.e. the whole playlist, so all 10 picked songs must have a preview.
        const string playlistId = "AAAAAAAAAAAAAAAAAAAAAA";
        _creditService.GetMaxSongsPerQuizAsync(_currentUser.UserId!.Value, Arg.Any<CancellationToken>())
            .Returns(QuizSongLimits.FreeTierMax);
        var tracks = Enumerable.Range(1, 15)
            .Select(i => new Track
            {
                Identifier = $"t{i}",
                Title = $"T{i}",
                Artist = "A",
                Album = "Al",
                Year = 2020,
                PreviewUrl = i <= 12 ? $"https://preview/{i}" : null
            })
            .ToArray();
        _spotifyApiService.GetPlaylistTracksAsync(playlistId).Returns(Result.Success<IReadOnlyList<Track>>(tracks));
        IReadOnlyList<string>? requested = null;
        _spotifyApiService.GetTracksAsync(Arg.Do<IReadOnlyList<string>>(ids => requested = ids))
            .Returns(call => Result.Success<IReadOnlyList<Track>>(
                [.. tracks.Where(t => call.ArgAt<IReadOnlyList<string>>(0).Contains(t.Identifier))]));
        _jobTrigger.TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("job-key");

        var result = await _handler.Handle(new GenerateQuizCommand { PlaylistUrl = $"https://open.spotify.com/playlist/{playlistId}" });

        result.IsSuccess.Should().BeTrue();
        requested.Should().NotBeNull().And.HaveCount(QuizSongLimits.FreeTierMax);
        tracks.Where(t => requested!.Contains(t.Identifier)).Should().OnlyContain(t => t.PreviewUrl != null);
    }

    [Theory]
    [InlineData(QuizSongLimits.PaidTierMax, null, 15)]
    [InlineData(QuizSongLimits.PaidTierMax, QuizLength.Short, 10)]
    [InlineData(QuizSongLimits.PaidTierMax, QuizLength.Medium, 15)]
    [InlineData(QuizSongLimits.PaidTierMax, QuizLength.Long, 25)]
    [InlineData(QuizSongLimits.FreeTierMax, null, 10)]
    [InlineData(QuizSongLimits.FreeTierMax, QuizLength.Long, 10)]
    public async Task Handle_WhenPlaylistUrlProvided_SamplesTheChosenLengthWithinTheTierCap(
        int tierCap, QuizLength? length, int expectedSongs)
    {
        const string playlistId = "BBBBBBBBBBBBBBBBBBBBBB";
        _creditService.GetMaxSongsPerQuizAsync(_currentUser.UserId!.Value, Arg.Any<CancellationToken>())
            .Returns(tierCap);
        var tracks = Enumerable.Range(1, 40)
            .Select(i => new Track
            {
                Identifier = $"t{i}",
                Title = $"T{i}",
                Artist = "A",
                Album = "Al",
                Year = 2020,
                PreviewUrl = $"https://preview/{i}"
            })
            .ToArray();
        _spotifyApiService.GetPlaylistTracksAsync(playlistId).Returns(Result.Success<IReadOnlyList<Track>>(tracks));
        IReadOnlyList<string>? requested = null;
        _spotifyApiService.GetTracksAsync(Arg.Do<IReadOnlyList<string>>(ids => requested = ids))
            .Returns(call => Result.Success<IReadOnlyList<Track>>(
                [.. tracks.Where(t => call.ArgAt<IReadOnlyList<string>>(0).Contains(t.Identifier))]));
        _jobTrigger.TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("job-key");

        var result = await _handler.Handle(new GenerateQuizCommand
        {
            PlaylistUrl = $"https://open.spotify.com/playlist/{playlistId}",
            Length = length
        });

        result.IsSuccess.Should().BeTrue();
        requested.Should().NotBeNull().And.HaveCount(expectedSongs);
    }

    [Theory]
    [InlineData(null, QuizSongLimits.PaidTierMax, 15)]
    [InlineData(null, QuizSongLimits.FreeTierMax, 10)]
    [InlineData(QuizLength.Long, QuizSongLimits.PaidTierMax, 25)]
    [InlineData(QuizLength.Medium, QuizSongLimits.FreeTierMax, 10)]
    [InlineData(QuizLength.Short, QuizSongLimits.PaidTierMax, 10)]
    public void TargetSongCount_UsesTheLengthCappedByTheTier(QuizLength? length, int tierCap, int expected)
    {
        GenerateQuizCommand.TargetSongCount(length, tierCap).Should().Be(expected);
    }

    [Fact]
    public async Task Handle_WhenPlaylistUrlInvalid_ReturnsFailure()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            PlaylistUrl = "not-a-spotify-url"
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(SpotifyErrors.InvalidPlaylistUrl);
    }

    [Fact]
    public async Task Handle_WhenLessThanTwoSongs_ReturnsFailure()
    {
        // Arrange
        var song = new Song
        {
            Identifier = "spotify-id-1",
            Title = "Song 1",
            Artist = "Artist 1",
            Album = "Album 1",
            Year = 2020
        };
        _context.Songs.Add(song);
        await _context.SaveChangesAsync();

        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([song.Id])
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(QuizErrors.InsufficientSongs);
    }

    [Fact]
    public async Task Handle_WhenSongNotFound_ReturnsFailure()
    {
        // Arrange
        var existingSong = new Song
        {
            Identifier = "spotify-id-1",
            Title = "Song 1",
            Artist = "Artist 1",
            Album = "Album 1",
            Year = 2020
        };
        _context.Songs.Add(existingSong);
        await _context.SaveChangesAsync();

        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([existingSong.Id, Guid.NewGuid()])
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(SongErrors.NotFound);
    }

    [Fact]
    public async Task Handle_WhenSongsNeedVerification_TriggersUpdateSongsJob()
    {
        // Arrange
        var song1 = new Song
        {
            Identifier = "spotify-id-1",
            Title = "Song 1",
            Artist = "Artist 1",
            Album = "Album 1",
            Year = 2020,
            IsOriginalReleaseVerified = false
        };
        var song2 = new Song
        {
            Identifier = "spotify-id-2",
            Title = "Song 2",
            Artist = "Artist 2",
            Album = "Album 2",
            Year = 2021,
            IsOriginalReleaseVerified = false
        };
        _context.Songs.AddRange(song1, song2);
        await _context.SaveChangesAsync();

        _jobTrigger.TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("update-job-key");

        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([song1.Id, song2.Id])
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Identifier.Should().Be("update-job-key");
        await _jobTrigger.Received(1).TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>());
        await _jobTrigger.DidNotReceive().TriggerGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Song[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>());
    }

    [Fact]
    public async Task Handle_WhenAllSongsVerified_TriggersGenerateQuizJobDirectly()
    {
        // Arrange
        var song1 = new Song
        {
            Identifier = "spotify-id-1",
            Title = "Song 1",
            Artist = "Artist 1",
            Album = "Album 1",
            Year = 2020,
            IsOriginalReleaseVerified = true
        };
        var song2 = new Song
        {
            Identifier = "spotify-id-2",
            Title = "Song 2",
            Artist = "Artist 2",
            Album = "Album 2",
            Year = 2021,
            IsOriginalReleaseVerified = true
        };
        _context.Songs.AddRange(song1, song2);
        await _context.SaveChangesAsync();

        _jobTrigger.TriggerGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Song[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("quiz-job-key");

        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([song1.Id, song2.Id])
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Identifier.Should().Be("quiz-job-key");
        await _jobTrigger.Received(1).TriggerGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Song[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>());
        await _jobTrigger.DidNotReceive().TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>());
    }

    [Fact]
    public async Task Handle_WhenSpotifyTrackIds_UpsertsNewSongsAndTriggersJob()
    {
        // Arrange
        var spotifyTrackIds = new ReadOnlyCollection<string>(["track-1", "track-2"]);

        _spotifyApiService.GetTracksAsync(Arg.Any<IReadOnlyList<string>>())
            .Returns(Result.Success<IReadOnlyList<Track>>(
            [
                new() { Identifier = "track-1", Title = "Song 1", Artist = "Artist 1", Album = "Album 1", Year = 2020 },
                new() { Identifier = "track-2", Title = "Song 2", Artist = "Artist 2", Album = "Album 2", Year = 2021 }
            ]));

        _jobTrigger.TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("update-job-key");

        var command = new GenerateQuizCommand
        {
            SpotifyTrackIds = spotifyTrackIds
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Identifier.Should().Be("update-job-key");

        // Verify songs were created in DB
        _context.Songs.Count().Should().Be(2);
        _context.Songs.Should().Contain(s => s.Identifier == "track-1");
        _context.Songs.Should().Contain(s => s.Identifier == "track-2");

        // New songs should be unverified, triggering UpdateSongsJob
        await _jobTrigger.Received(1).TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>());
    }

    [Fact]
    public async Task Handle_WhenSpotifyTrackIds_ReusesExistingSongs()
    {
        // Arrange - one song already exists
        var existingSong = new Song
        {
            Identifier = "track-1",
            Title = "Existing Song",
            Artist = "Existing Artist",
            Album = "Existing Album",
            Year = 2020,
            IsOriginalReleaseVerified = true
        };
        _context.Songs.Add(existingSong);
        await _context.SaveChangesAsync();

        var spotifyTrackIds = new ReadOnlyCollection<string>(["track-1", "track-2"]);

        // Only track-2 needs to be fetched from Spotify
        _spotifyApiService.GetTracksAsync(Arg.Is<IReadOnlyList<string>>(ids => ids.Count == 1 && ids[0] == "track-2"))
            .Returns(Result.Success<IReadOnlyList<Track>>(
            [
                new() { Identifier = "track-2", Title = "Song 2", Artist = "Artist 2", Album = "Album 2", Year = 2021 }
            ]));

        _jobTrigger.TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("update-job-key");

        var command = new GenerateQuizCommand
        {
            SpotifyTrackIds = spotifyTrackIds
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();

        // Should have 2 songs total (1 existing + 1 new)
        _context.Songs.Count().Should().Be(2);

        // Spotify API should only have been called for the new track
        await _spotifyApiService.Received(1).GetTracksAsync(Arg.Is<IReadOnlyList<string>>(ids => ids.Count == 1));
    }

    [Fact]
    public async Task Handle_WhenNeitherSongIdsNorSpotifyTrackIds_ReturnsFailure()
    {
        // Arrange
        var command = new GenerateQuizCommand();

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(QuizErrors.InsufficientSongs);
    }

    [Fact]
    public async Task Handle_WhenFreeTierAndTooManySongs_ReturnsFreeTierFailure()
    {
        // Arrange — free tier cap is 10; select 11 verified songs
        _creditService.GetMaxSongsPerQuizAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(QuizSongLimits.FreeTierMax);

        var songs = CreateVerifiedSongs(QuizSongLimits.FreeTierMax + 1);
        _context.Songs.AddRange(songs);
        await _context.SaveChangesAsync();

        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>(songs.Select(s => s.Id).ToList())
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(QuizErrors.TooManySongsForFreeTier);
        await _creditService.DidNotReceive().UseCreditAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenFreeTierAtCap_Succeeds()
    {
        // Arrange — free tier cap is 10; select exactly 10 verified songs
        _creditService.GetMaxSongsPerQuizAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(QuizSongLimits.FreeTierMax);

        var songs = CreateVerifiedSongs(QuizSongLimits.FreeTierMax);
        _context.Songs.AddRange(songs);
        await _context.SaveChangesAsync();

        _jobTrigger.TriggerGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Song[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("quiz-job-key");

        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>(songs.Select(s => s.Id).ToList())
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Identifier.Should().Be("quiz-job-key");
    }

    [Fact]
    public async Task Handle_WhenFreeTierAndPlaylistExceedsCap_SamplesDownToCap()
    {
        // Arrange — free tier cap is 10; playlist has 15 tracks
        _creditService.GetMaxSongsPerQuizAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(QuizSongLimits.FreeTierMax);

        const string playlistId = "37i9dQZF1DXcBWIGoYBM5M";
        var tracks = Enumerable.Range(1, 15)
            .Select(i => new Track { Identifier = $"track-{i}", Title = $"T{i}", Artist = $"A{i}", Album = $"Al{i}", Year = 2020 })
            .ToArray();

        _spotifyApiService.GetPlaylistTracksAsync(playlistId)
            .Returns(Result.Success<IReadOnlyList<Track>>(tracks));
        _spotifyApiService.GetTracksAsync(Arg.Any<IReadOnlyList<string>>())
            .Returns(ci => Result.Success<IReadOnlyList<Track>>(
                ((IReadOnlyList<string>)ci[0])
                    .Select(id => new Track { Identifier = id, Title = id, Artist = "A", Album = "Al", Year = 2020 })
                    .ToList()));

        Guid[]? capturedSongIds = null;
        _jobTrigger.TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Do<Guid[]>(ids => capturedSongIds = ids), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("update-job-key");

        var command = new GenerateQuizCommand
        {
            PlaylistUrl = $"https://open.spotify.com/playlist/{playlistId}"
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        capturedSongIds.Should().NotBeNull();
        capturedSongIds!.Length.Should().Be(QuizSongLimits.FreeTierMax);
    }

    [Fact]
    public async Task Handle_WhenFreeTierAndTooManySpotifyTrackIds_FailsBeforeCallingSpotify()
    {
        // Arrange
        _creditService.GetMaxSongsPerQuizAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(QuizSongLimits.FreeTierMax);

        var command = new GenerateQuizCommand
        {
            SpotifyTrackIds = Enumerable.Range(1, QuizSongLimits.FreeTierMax + 1).Select(i => $"track-{i}").ToList()
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(QuizErrors.TooManySongsForFreeTier);
        await _spotifyApiService.DidNotReceive().GetTracksAsync(Arg.Any<IReadOnlyList<string>>());
        _context.Songs.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_WhenAdmin_DoesNotSpendCredit()
    {
        // Arrange
        _currentUser.IsAdmin.Returns(true);
        var songs = CreateVerifiedSongs(3);
        _context.Songs.AddRange(songs);
        await _context.SaveChangesAsync();

        _jobTrigger.TriggerGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Song[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("job-key");

        var command = new GenerateQuizCommand
        {
            SongIds = songs.Select(s => s.Id).ToList()
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _creditService.DidNotReceive().UseCreditAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSchedulingFails_RefundsCredit()
    {
        // Arrange
        var songs = CreateVerifiedSongs(3);
        _context.Songs.AddRange(songs);
        await _context.SaveChangesAsync();

        _jobTrigger.TriggerGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Song[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns<string>(_ => throw new InvalidOperationException("scheduler down"));

        var command = new GenerateQuizCommand
        {
            SongIds = songs.Select(s => s.Id).ToList()
        };

        // Act
        var act = () => _handler.Handle(command);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        await _creditService.Received(1).RefundCreditAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(QuizStyle.Festive)]
    [InlineData(QuizStyle.Nerdy)]
    public async Task Handle_PassesChosenStyleToTheGenerationJob(QuizStyle style)
    {
        var songs = CreateVerifiedSongs(2);
        _context.Songs.AddRange(songs);
        await _context.SaveChangesAsync();
        _jobTrigger.TriggerGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Song[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("quiz-job-key");

        var result = await _handler.Handle(new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([.. songs.Select(s => s.Id)]),
            Style = style
        });

        result.IsSuccess.Should().BeTrue();
        await _jobTrigger.Received(1).TriggerGenerateQuizJob(
            Arg.Any<Guid>(), Arg.Any<Song[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), style, Arg.Any<string?>());
    }

    [Fact]
    public async Task Handle_PassesStyleWhenSongsNeedVerificationFirst()
    {
        var song = new Song { Identifier = "unverified", Title = "T", Artist = "A", Album = "Al", Year = 2020 };
        var song2 = new Song { Identifier = "unverified-2", Title = "T2", Artist = "A2", Album = "Al2", Year = 2021 };
        _context.Songs.AddRange(song, song2);
        await _context.SaveChangesAsync();
        _jobTrigger.TriggerUpdateSongsAndGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), Arg.Any<QuizStyle>(), Arg.Any<string?>())
            .Returns("update-job-key");

        var result = await _handler.Handle(new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([song.Id, song2.Id]),
            Style = QuizStyle.Nerdy
        });

        result.IsSuccess.Should().BeTrue();
        await _jobTrigger.Received(1).TriggerUpdateSongsAndGenerateQuizJob(
            Arg.Any<Guid>(), Arg.Any<Guid[]>(), Arg.Any<Guid?>(), Arg.Any<QuizRound[]?>(), QuizStyle.Nerdy, Arg.Any<string?>());
    }

    private static List<Song> CreateVerifiedSongs(int count) =>
        Enumerable.Range(1, count)
            .Select(i => new Song
            {
                Identifier = $"spotify-id-{i}",
                Title = $"Song {i}",
                Artist = $"Artist {i}",
                Album = $"Album {i}",
                Year = 2020,
                IsOriginalReleaseVerified = true
            })
            .ToList();

    public void Dispose()
    {
        _context.Dispose();
    }
}