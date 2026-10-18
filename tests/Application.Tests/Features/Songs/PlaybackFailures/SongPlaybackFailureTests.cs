using Application.Common.Interfaces;
using Application.Features.AdminStats.Queries;
using Application.Features.Retention.Commands;
using Application.Features.Songs.PlaybackFailures;
using Application.Tests.Features.DailyChallenges;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using Infrastructure.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Songs.PlaybackFailures;

public sealed class SongPlaybackFailureTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 10, 18, 12, 0, 0, TimeSpan.Zero);

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly TestTimeProvider _time = new(Now);
    private readonly RateLimitService _rateLimit = new(NullLogger<RateLimitService>.Instance);
    private readonly ICurrentUser _admin = Substitute.For<ICurrentUser>();
    private readonly IPreviewLookupService _previews = Substitute.For<IPreviewLookupService>();
    private readonly ICacheInvalidationService _cache = Substitute.For<ICacheInvalidationService>();

    // The rate limiter keeps its state per process, so each test uses its own addresses
    private readonly string _ipPrefix = Guid.NewGuid().ToString("N");

    public SongPlaybackFailureTests()
    {
        _admin.IsAdmin.Returns(true);
        _admin.UserId.Returns(Guid.NewGuid());
    }

    public void Dispose() => _context.Dispose();

    private async Task<Song> AddSongAsync(string? previewUrl = "https://cdnt-preview.dzcdn.net/api/1/1/a/b/c.mp3?hdnea=exp=1~hmac=x")
    {
        var song = new Song { Identifier = Guid.NewGuid().ToString("N"), Artist = "ABBA", Title = "Waterloo", PreviewUrl = previewUrl };
        _context.Songs.Add(song);
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return song;
    }

    private Task<Result> Report(Guid? songId, string? url = null, string errorType = "network", string source = "solo", string ip = "1.2.3.4") =>
        new ReportSongPlaybackFailureCommandHandler(_context, _rateLimit, _time, NullLogger<ReportSongPlaybackFailureCommandHandler>.Instance)
            .Handle(new ReportSongPlaybackFailureCommand { SongId = songId, PreviewUrl = url, ErrorType = errorType, Source = source, ClientIp = $"{_ipPrefix}-{ip}" });

    [Theory]
    [InlineData("boom", "solo")]
    [InlineData("network", "somewhere")]
    public async Task Rejects_unknown_error_types_and_sources(string errorType, string source)
    {
        var song = await AddSongAsync();

        var result = await Report(song.Id, errorType: errorType, source: source);

        result.ApplicationError.Should().Be(PlaybackFailureErrors.InvalidReport);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("javascript:alert(1)")]
    [InlineData("not a url")]
    public async Task Rejects_reports_without_a_song_or_a_usable_url(string? url)
    {
        var result = await Report(null, url);

        result.ApplicationError.Should().Be(PlaybackFailureErrors.InvalidReport);
    }

    [Fact]
    public async Task Counts_per_day_type_and_source_and_keeps_only_the_host()
    {
        var song = await AddSongAsync();

        await Report(song.Id, "https://cdnt-preview.dzcdn.net/api/1/1/a/b/c.mp3?hdnea=secret", ip: "1.1.1.1");
        await Report(song.Id, ip: "2.2.2.2");
        await Report(song.Id, errorType: "decode", ip: "3.3.3.3");

        var rows = await _context.SongPlaybackFailures.ToListAsync();
        rows.Should().HaveCount(2);
        rows.Single(r => r.ErrorType == "network").Count.Should().Be(2);
        rows.Single(r => r.ErrorType == "network").PreviewHost.Should().Be("cdnt-preview.dzcdn.net");
        rows.Should().OnlyContain(r => r.Day == new DateOnly(2026, 10, 18));
    }

    [Fact]
    public async Task Finds_the_song_by_its_preview_address_ignoring_the_query_string()
    {
        var song = await AddSongAsync();

        var result = await Report(null, "https://cdnt-preview.dzcdn.net/api/1/1/a/b/c.mp3?hdnea=other-token", source: "tv");

        result.IsSuccess.Should().BeTrue();
        (await _context.SongPlaybackFailures.SingleAsync()).SongId.Should().Be(song.Id);
    }

    [Fact]
    public async Task Unknown_songs_are_ignored_silently()
    {
        var result = await Report(Guid.NewGuid());

        result.IsSuccess.Should().BeTrue();
        (await _context.SongPlaybackFailures.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task The_same_browser_counts_a_song_once_per_hour()
    {
        var song = await AddSongAsync();

        await Report(song.Id);
        await Report(song.Id);

        (await _context.SongPlaybackFailures.SingleAsync()).Count.Should().Be(1);
    }

    [Fact]
    public async Task A_flood_from_one_address_is_dropped()
    {
        var songs = new List<Song>();
        for (var i = 0; i <= ReportSongPlaybackFailureCommandHandler.MaxReportsPerHour; i++)
        {
            songs.Add(await AddSongAsync($"https://audio.example.com/{i}.m4a"));
        }

        foreach (var song in songs)
        {
            (await Report(song.Id)).IsSuccess.Should().BeTrue();
        }

        (await _context.SongPlaybackFailures.CountAsync()).Should().Be(ReportSongPlaybackFailureCommandHandler.MaxReportsPerHour);
    }

    [Fact]
    public async Task Admin_list_sums_the_period_sorted_by_failures()
    {
        var often = await AddSongAsync("https://a.example.com/1.m4a");
        var rarely = await AddSongAsync("https://a.example.com/2.m4a");
        var old = await AddSongAsync("https://a.example.com/3.m4a");
        _context.SongPlaybackFailures.AddRange(
            new SongPlaybackFailure { SongId = often.Id, Day = new DateOnly(2026, 10, 18), ErrorType = "network", Source = "host", Count = 3, LastFailedAt = Now },
            new SongPlaybackFailure { SongId = often.Id, Day = new DateOnly(2026, 10, 15), ErrorType = "decode", Source = "solo", Count = 2, LastFailedAt = Now.AddDays(-3) },
            new SongPlaybackFailure { SongId = rarely.Id, Day = new DateOnly(2026, 10, 17), ErrorType = "network", Source = "tv", Count = 1, LastFailedAt = Now.AddDays(-1) },
            new SongPlaybackFailure { SongId = old.Id, Day = new DateOnly(2026, 9, 1), ErrorType = "network", Source = "tv", Count = 9, LastFailedAt = Now.AddDays(-47) });
        await _context.SaveChangesAsync();

        var result = await new GetSongPlaybackFailuresQueryHandler(_context, _admin, _time).Handle(new GetSongPlaybackFailuresQuery { Days = 7 });

        result.Value.TotalCount.Should().Be(2);
        result.Value.Items.Select(i => i.SongId).Should().Equal(often.Id, rarely.Id);
        var first = result.Value.Items[0];
        first.Failures.Should().Be(5);
        first.ErrorTypes.Should().Contain(new KeyValuePair<string, int>("decode", 2));
        first.Sources.Should().Contain(new KeyValuePair<string, int>("host", 3));
        first.HasPreview.Should().BeTrue();
        first.CurrentPreviewHost.Should().Be("a.example.com");
    }

    [Fact]
    public async Task Admin_list_rejects_other_periods_and_non_admins()
    {
        (await new GetSongPlaybackFailuresQueryHandler(_context, _admin, _time).Handle(new GetSongPlaybackFailuresQuery { Days = 14 }))
            .ApplicationError.Should().Be(PlaybackFailureErrors.InvalidDays);

        var user = Substitute.For<ICurrentUser>();
        (await new GetSongPlaybackFailuresQueryHandler(_context, user, _time).Handle(new GetSongPlaybackFailuresQuery()))
            .ApplicationError.Should().Be(UserErrors.NotAuthorized);
    }

    private SongPlaybackActionCommandHandler Actions(ICurrentUser user) =>
        new(_context, user, _previews, _cache, NullLogger<SongPlaybackActionCommandHandler>.Instance);

    [Fact]
    public async Task Refresh_saves_the_new_preview_and_invalidates_quizzes()
    {
        var song = await AddSongAsync();
        _previews.LookupPreviewUrlAsync(song.Isrc, song.Artist, song.Title, Arg.Any<CancellationToken>())
            .Returns(Result.Success<string?>("https://audio-ssl.itunes.apple.com/new.m4a"));

        var result = await Actions(_admin).Handle(new SongPlaybackActionCommand(song.Id, SongPlaybackAction.RefreshPreview));

        result.Value.PreviewHost.Should().Be("audio-ssl.itunes.apple.com");
        (await _context.Songs.SingleAsync()).PreviewUrl.Should().Be("https://audio-ssl.itunes.apple.com/new.m4a");
        _cache.Received().InvalidateAllQuizzes();
    }

    [Fact]
    public async Task Remove_and_resolve()
    {
        var song = await AddSongAsync();
        await Report(song.Id);

        (await Actions(_admin).Handle(new SongPlaybackActionCommand(song.Id, SongPlaybackAction.Resolve))).IsSuccess.Should().BeTrue();
        (await _context.SongPlaybackFailures.CountAsync()).Should().Be(0);

        var removed = await Actions(_admin).Handle(new SongPlaybackActionCommand(song.Id, SongPlaybackAction.RemovePreview));
        removed.Value.HasPreview.Should().BeFalse();
        (await _context.Songs.SingleAsync()).PreviewUrl.Should().BeNull();
    }

    [Fact]
    public async Task Actions_require_an_admin()
    {
        var song = await AddSongAsync();

        var result = await Actions(Substitute.For<ICurrentUser>()).Handle(new SongPlaybackActionCommand(song.Id, SongPlaybackAction.RefreshPreview));

        result.ApplicationError.Should().Be(UserErrors.NotAuthorized);
        await _previews.DidNotReceiveWithAnyArgs().LookupPreviewUrlAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Badges_count_songs_failing_in_the_last_day()
    {
        var a = await AddSongAsync("https://a.example.com/1.m4a");
        var b = await AddSongAsync("https://a.example.com/2.m4a");
        _context.SongPlaybackFailures.AddRange(
            new SongPlaybackFailure { SongId = a.Id, Day = new DateOnly(2026, 10, 18), ErrorType = "network", Source = "host", Count = 1, LastFailedAt = Now.AddHours(-2) },
            new SongPlaybackFailure { SongId = a.Id, Day = new DateOnly(2026, 10, 18), ErrorType = "decode", Source = "host", Count = 1, LastFailedAt = Now.AddHours(-1) },
            new SongPlaybackFailure { SongId = b.Id, Day = new DateOnly(2026, 10, 16), ErrorType = "network", Source = "host", Count = 1, LastFailedAt = Now.AddDays(-2) });
        await _context.SaveChangesAsync();

        var badges = await new GetAdminBadgesQueryHandler(_context, _time).Handle(new GetAdminBadgesQuery());

        badges.Value.SongPlaybackFailures.Should().Be(1);
    }

    [Fact]
    public async Task Retention_deletes_old_counts()
    {
        var song = await AddSongAsync();
        _context.SongPlaybackFailures.AddRange(
            new SongPlaybackFailure { SongId = song.Id, Day = new DateOnly(2026, 6, 1), ErrorType = "network", Source = "host", Count = 1, LastFailedAt = Now.AddDays(-139) },
            new SongPlaybackFailure { SongId = song.Id, Day = new DateOnly(2026, 10, 1), ErrorType = "network", Source = "host", Count = 1, LastFailedAt = Now.AddDays(-17) });
        await _context.SaveChangesAsync();

        var result = await new ApplyDataRetentionCommandHandler(_context, NullLogger<ApplyDataRetentionCommandHandler>.Instance)
            .Handle(new ApplyDataRetentionCommand
            {
                Now = Now,
                UnverifiedAccountRetention = TimeSpan.FromDays(30),
                ReengagementProtection = TimeSpan.FromDays(14),
                ContactMessageRetention = TimeSpan.FromDays(365),
                TokenRetention = TimeSpan.FromDays(30),
                IpAddressRetention = TimeSpan.FromDays(30),
                ReportRetention = TimeSpan.FromDays(180)
            });

        result.Value.PlaybackFailuresDeleted.Should().Be(1);
        (await _context.SongPlaybackFailures.CountAsync()).Should().Be(1);
    }
}
