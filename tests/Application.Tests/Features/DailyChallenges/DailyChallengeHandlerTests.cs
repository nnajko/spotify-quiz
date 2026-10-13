using Application.Common.Interfaces;
using Application.Features.DailyChallenges;
using Application.Features.DailyChallenges.Commands;
using Application.Features.DailyChallenges.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.DailyChallenges;

public sealed class DailyChallengeHandlerTests : IDisposable
{
    private const string PlayerKey = "browser-key-123";

    // 10:00 UTC on 20 Nov 2026 = 11:00 in Stockholm, same date.
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 20);

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly ICurrentUser _anonymous = Substitute.For<ICurrentUser>();
    private readonly TestTimeProvider _time = new(Now);

    public DailyChallengeHandlerTests()
    {
        for (var i = 1; i <= 12; i++)
        {
            _context.Songs.Add(new Song
            {
                Identifier = $"track{i}",
                Artist = $"Artist {i}",
                Title = $"Title {i}",
                PreviewUrl = $"https://example.com/{i}.mp3"
            });
        }

        // A song without a preview must never be picked.
        _context.Songs.Add(new Song { Identifier = "nopreview", Artist = "No", Title = "Preview" });
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    private GetDailyChallengeQueryHandler QueryHandler(ICurrentUser? user = null) => new(_context, user ?? _anonymous, _time);

    private SubmitDailyGuessCommandHandler GuessHandler(ICurrentUser? user = null) => new(_context, user ?? _anonymous, _time);

    [Fact]
    public async Task GetToday_CreatesOneChallengeWithFiveSongsThatHavePreviews()
    {
        var first = await QueryHandler().Handle(new GetDailyChallengeQuery(PlayerKey));
        var second = await QueryHandler().Handle(new GetDailyChallengeQuery(PlayerKey));

        first.IsSuccess.Should().BeTrue();
        first.Value.Date.Should().Be(Today);
        first.Value.Number.Should().Be(DailyChallengeCalendar.NumberFor(Today));
        first.Value.Songs.Should().HaveCount(DailyChallenge.SongCount);
        first.Value.Songs.Should().OnlyContain(s => s.PreviewUrl != null);
        first.Value.Progress.Marks.Should().Be("_____");
        first.Value.Progress.Reveals.Should().BeEmpty();

        second.Value.Songs.Select(s => s.PreviewUrl).Should().Equal(first.Value.Songs.Select(s => s.PreviewUrl));
        _context.DailyChallenges.Should().HaveCount(1);
    }

    [Fact]
    public void Pick_IsDeterministicAndPrefersSongsNotUsedRecently()
    {
        var ids = Enumerable.Range(0, 20).Select(_ => Guid.NewGuid()).ToList();
        var recent = ids.Take(15).ToHashSet();

        var pick = DailyChallengeStore.Pick(ids, recent, Today);
        var again = DailyChallengeStore.Pick(ids.AsEnumerable().Reverse(), recent, Today);

        pick.Should().HaveCount(5).And.OnlyContain(id => !recent.Contains(id));
        again.Should().Equal(pick);
        DailyChallengeStore.Pick(ids, recent, Today.AddDays(1)).Should().HaveCount(5);
    }

    [Fact]
    public async Task Guess_ScoresServerSideAndFirstGuessIsFinal()
    {
        await QueryHandler().Handle(new GetDailyChallengeQuery(PlayerKey));
        var slot = _context.DailyChallengeSongs.Single(s => s.Position == 1);
        var song = _context.Songs.Single(s => s.Id == slot.SongId);

        var right = await GuessHandler().Handle(new SubmitDailyGuessCommand
        {
            PlayerKey = PlayerKey,
            Position = 1,
            Artist = song.Artist.ToUpperInvariant(),
            Title = song.Title
        });

        right.IsSuccess.Should().BeTrue();
        right.Value.Reveal.Mark.Should().Be("B");
        right.Value.Reveal.Artist.Should().Be(song.Artist);
        right.Value.Progress.Marks.Should().Be("B____");

        // A second, wrong guess for the same position does not change the stored result.
        var retry = await GuessHandler().Handle(new SubmitDailyGuessCommand
        {
            PlayerKey = PlayerKey,
            Position = 1,
            Artist = "nope"
        });
        retry.Value.Reveal.Mark.Should().Be("B");
        retry.Value.Progress.Marks.Should().Be("B____");
    }

    [Fact]
    public async Task Guess_AllPositionsAnswered_CompletesWithScore()
    {
        await QueryHandler().Handle(new GetDailyChallengeQuery(PlayerKey));
        var slots = _context.DailyChallengeSongs.OrderBy(s => s.Position).ToList();

        foreach (var slot in slots)
        {
            var song = _context.Songs.Single(s => s.Id == slot.SongId);
            await GuessHandler().Handle(new SubmitDailyGuessCommand
            {
                PlayerKey = PlayerKey,
                Position = slot.Position,
                // Only the artist right on song 2, nothing on song 5, everything else right.
                Artist = slot.Position == 5 ? "" : song.Artist,
                Title = slot.Position is 2 or 5 ? "" : song.Title
            });
        }

        var today = await QueryHandler().Handle(new GetDailyChallengeQuery(PlayerKey));
        today.Value.Progress.Marks.Should().Be("BABBN");
        today.Value.Progress.Completed.Should().BeTrue();
        today.Value.Progress.Score.Should().Be(3);
        today.Value.Progress.Reveals.Should().HaveCount(5);
    }

    [Fact]
    public async Task Guess_WhenAnonymousWithoutValidKey_Fails()
    {
        var result = await GuessHandler().Handle(new SubmitDailyGuessCommand { PlayerKey = "short", Position = 1 });

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(DailyChallengeErrors.PlayerKeyRequired);
    }

    [Fact]
    public async Task Progress_IsSeparatePerPlayer()
    {
        await QueryHandler().Handle(new GetDailyChallengeQuery(PlayerKey));
        await GuessHandler().Handle(new SubmitDailyGuessCommand { PlayerKey = PlayerKey, Position = 3, Artist = "x" });

        var other = await QueryHandler().Handle(new GetDailyChallengeQuery("another-browser-key"));
        var user = Substitute.For<ICurrentUser>();
        user.UserId.Returns(Guid.NewGuid());
        var loggedIn = await QueryHandler(user).Handle(new GetDailyChallengeQuery(PlayerKey));

        other.Value.Progress.Marks.Should().Be("_____");
        loggedIn.Value.Progress.Marks.Should().Be("_____");
    }

    [Fact]
    public async Task AdminSet_IsRejectedOnceSomeoneHasPlayed()
    {
        await QueryHandler().Handle(new GetDailyChallengeQuery(PlayerKey));
        var songIds = _context.Songs.Where(s => s.PreviewUrl != null).Select(s => s.Id).Take(5).ToList();
        var handler = new AdminSetDailyChallengeCommandHandler(_context, _time);

        var beforePlay = await handler.Handle(new AdminSetDailyChallengeCommand { Date = Today, SongIds = songIds });
        beforePlay.IsSuccess.Should().BeTrue();
        _context.DailyChallenges.Single().IsOverridden.Should().BeTrue();
        _context.DailyChallengeSongs.Select(s => s.SongId).Should().BeEquivalentTo(songIds);

        await GuessHandler().Handle(new SubmitDailyGuessCommand { PlayerKey = PlayerKey, Position = 1 });
        var afterPlay = await handler.Handle(new AdminSetDailyChallengeCommand { Date = Today, SongIds = songIds });

        afterPlay.IsFailure.Should().BeTrue();
        afterPlay.ApplicationError.Should().Be(DailyChallengeErrors.AlreadyPlayed);
    }

    [Fact]
    public async Task AdminSet_RejectsPastDatesAndSongsWithoutPreview()
    {
        var handler = new AdminSetDailyChallengeCommandHandler(_context, _time);
        var withPreview = _context.Songs.Where(s => s.PreviewUrl != null).Select(s => s.Id).Take(4).ToList();
        var noPreview = _context.Songs.Single(s => s.PreviewUrl == null).Id;

        var past = await handler.Handle(new AdminSetDailyChallengeCommand { Date = Today.AddDays(-1), SongIds = withPreview });
        var invalid = await handler.Handle(new AdminSetDailyChallengeCommand { Date = Today.AddDays(2), SongIds = [.. withPreview, noPreview] });

        past.ApplicationError.Should().Be(DailyChallengeErrors.DateInPast);
        invalid.ApplicationError.Should().Be(DailyChallengeErrors.InvalidSongs);
    }

    [Fact]
    public async Task Stats_ComputeStreaksAndDistributionForUser()
    {
        var userId = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.UserId.Returns(userId);

        foreach (var (daysAgo, marks) in new[] { (0, "BBBBB"), (1, "BBNNN"), (3, "NNNNN") })
        {
            var date = Today.AddDays(-daysAgo);
            var challenge = new DailyChallenge { Date = date, Number = DailyChallengeCalendar.NumberFor(date) };
            _context.DailyChallenges.Add(challenge);
            _context.DailyChallengeResults.Add(new DailyChallengeResult
            {
                DailyChallengeId = challenge.Id,
                ChallengeDate = date,
                UserId = userId,
                Marks = marks,
                CompletedAt = Now
            });
        }

        await _context.SaveChangesAsync();

        var stats = await new GetDailyStatsQueryHandler(_context, user, _time).Handle(new GetDailyStatsQuery());

        stats.Value.Played.Should().Be(3);
        stats.Value.CurrentStreak.Should().Be(2);
        stats.Value.MaxStreak.Should().Be(2);
        stats.Value.Distribution.Should().Equal(1, 0, 1, 0, 0, 1);
        stats.Value.LastPlayedNumber.Should().Be(DailyChallengeCalendar.NumberFor(Today));
    }
}
