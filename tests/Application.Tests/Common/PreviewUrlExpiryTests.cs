using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.Previews;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Common;

public sealed class PreviewUrlExpiryTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 12, 0, 0, TimeSpan.Zero);

    private static string Deezer(DateTimeOffset expires) =>
        $"https://cdnt-preview.dzcdn.net/api/1/1/a/b/c/0/abc.mp3?hdnea=exp={expires.ToUnixTimeSeconds()}~acl=/api/1/1/a/b/c/0/abc.mp3*~data=user_id=0,application_id=42~hmac=deadbeef";

    [Fact]
    public void SignedDeezerLink_HasAnExpiry_OtherLinksDont()
    {
        PreviewUrlExpiry.ExpiresAt(Deezer(Now.AddHours(1))).Should().Be(Now.AddHours(1));
        PreviewUrlExpiry.ExpiresAt("https://audio-ssl.itunes.apple.com/itunes-assets/AudioPreview/x.m4a").Should().BeNull();
        PreviewUrlExpiry.ExpiresAt("https://p.scdn.co/mp3-preview/abc").Should().BeNull();
        PreviewUrlExpiry.ExpiresAt(null).Should().BeNull();
    }

    [Fact]
    public void NeedsRefresh_WhenExpiredOrExpiringWithinTheWindow()
    {
        PreviewUrlExpiry.NeedsRefresh(Deezer(Now.AddMinutes(-1)), Now, TimeSpan.Zero).Should().BeTrue();
        PreviewUrlExpiry.NeedsRefresh(Deezer(Now.AddHours(2)), Now, TimeSpan.FromHours(4)).Should().BeTrue();
        PreviewUrlExpiry.NeedsRefresh(Deezer(Now.AddHours(6)), Now, TimeSpan.FromHours(4)).Should().BeFalse();
        PreviewUrlExpiry.NeedsRefresh("https://audio-ssl.itunes.apple.com/x.m4a", Now, TimeSpan.FromDays(365)).Should().BeFalse();
    }

    [Fact]
    public void CacheDuration_NeverOutlivesTheLink()
    {
        var max = TimeSpan.FromDays(30);

        PreviewUrlExpiry.CacheDuration("https://audio-ssl.itunes.apple.com/x.m4a", Now, max).Should().Be(max);
        PreviewUrlExpiry.CacheDuration(Deezer(Now.AddHours(1)), Now, max).Should().Be(TimeSpan.FromMinutes(50));
        PreviewUrlExpiry.CacheDuration(Deezer(Now.AddMinutes(5)), Now, max).Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public async Task QuizRefresh_SwapsOnlyExpiringLinks()
    {
        var expiring = Song(Deezer(Now.AddMinutes(30)));
        var stable = Song("https://audio-ssl.itunes.apple.com/stable.m4a");
        var quiz = Quiz(expiring, stable);
        var refresher = new FakeRefresher(new Dictionary<Guid, string?> { [expiring.Id] = "https://audio-ssl.itunes.apple.com/fresh.m4a" });

        var result = await QuizPreviewRefresh.ApplyAsync(quiz, refresher, Now, CancellationToken.None);

        var songs = result.Sections.SelectMany(s => s.Questions).Select(q => q.Song!).ToList();
        songs[0].PreviewUrl.Should().Be("https://audio-ssl.itunes.apple.com/fresh.m4a");
        songs[1].PreviewUrl.Should().Be("https://audio-ssl.itunes.apple.com/stable.m4a");
        refresher.Requested.Should().Equal(expiring.Id);
    }

    [Fact]
    public async Task QuizRefresh_SkipsTheRefresherWhenNothingExpires()
    {
        var quiz = Quiz(Song("https://audio-ssl.itunes.apple.com/stable.m4a"));
        var refresher = new FakeRefresher([]);

        var result = await QuizPreviewRefresh.ApplyAsync(quiz, refresher, Now, CancellationToken.None);

        result.Should().BeSameAs(quiz);
        refresher.Requested.Should().BeEmpty();
    }

    private static SongDto Song(string previewUrl) => new()
    {
        Id = Guid.NewGuid(), Identifier = "x", Title = "T", Artist = "A", Album = "B", Year = 2000, PreviewUrl = previewUrl
    };

    private static QuizDto Quiz(params SongDto[] songs) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Q",
        Description = "d",
        DecisiveQuestion = "?",
        DecisiveAnswer = "1",
        IsPublic = false,
        PublicationStatus = "Draft",
        Sections =
        [
            new SectionDto
            {
                Id = Guid.NewGuid(),
                Title = "S",
                Description = string.Empty,
                Questions = [.. songs.Select(s => new QuestionDto { Id = Guid.NewGuid(), SongId = s.Id, Question = "q", Answer = "a", Song = s })]
            }
        ]
    };

    private sealed class FakeRefresher(Dictionary<Guid, string?> fresh) : IPreviewRefresher
    {
        public List<Guid> Requested { get; } = [];

        public Task<IReadOnlyDictionary<Guid, string?>> RefreshExpiringAsync(IReadOnlyCollection<Guid> songIds, TimeSpan validFor, CancellationToken cancellationToken = default)
        {
            Requested.AddRange(songIds);
            return Task.FromResult<IReadOnlyDictionary<Guid, string?>>(fresh);
        }
    }
}
