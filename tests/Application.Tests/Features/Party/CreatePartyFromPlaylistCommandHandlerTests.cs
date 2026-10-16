using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Party.Commands;
using Application.Tests.Features.DailyChallenges;

using Common.Tests.Fixtures;

using FluentAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Party;

public sealed class CreatePartyFromPlaylistCommandHandlerTests : IDisposable
{
    private const string PlaylistId = "4uLU6hMCjMI75M1A2tKUQC";
    private const string PlaylistUrl = "https://open.spotify.com/playlist/" + PlaylistId;

    private static readonly (string Title, string Artist)[] Hits =
    [
        ("Waterloo", "ABBA"), ("Take On Me", "a-ha"), ("Like a Prayer", "Madonna"), ("Billie Jean", "Michael Jackson"),
        ("Livin' on a Prayer", "Bon Jovi"), ("Jump", "Van Halen"), ("Faith", "George Michael"), ("Africa", "Toto"),
        ("Rain", "Eurythmics"), ("Holiday", "Green Day"), ("Vogue", "Madonna 2"), ("Kiss", "Prince")
    ];

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ISpotifyApiService _spotify = Substitute.For<ISpotifyApiService>();
    private readonly IPreviewLookupService _previews = Substitute.For<IPreviewLookupService>();
    private readonly IRateLimitService _rateLimit = Substitute.For<IRateLimitService>();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly CreatePartyFromPlaylistCommandHandler _handler;

    public CreatePartyFromPlaylistCommandHandlerTests()
    {
        _currentUser.UserId.Returns(_userId);
        _currentUser.IsAuthenticated.Returns(true);
        _rateLimit.TryAcquire(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>()).Returns(true);
        _previews.LookupPreviewUrlAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<string?>(null));
        _spotify.GetPlaylistNameAsync(PlaylistId).Returns(Result.Success("80-talsfest"));
        UsePlaylist(Hits.Length, withPreviews: Hits.Length);

        _handler = new CreatePartyFromPlaylistCommandHandler(_context, _currentUser, _spotify, _previews, _rateLimit, new TestTimeProvider(DateTimeOffset.UtcNow));
    }

    public void Dispose() => _context.Dispose();

    private void UsePlaylist(int count, int withPreviews)
    {
        var tracks = Hits.Take(count).Select((hit, i) => new Track
        {
            Identifier = $"track{i}",
            Title = hit.Title,
            Artist = hit.Artist,
            Album = "Album",
            Year = 1985,
            PreviewUrl = i < withPreviews ? $"https://p.scdn.co/{i}.mp3" : null
        }).ToList();
        _spotify.GetPlaylistTracksAsync(PlaylistId).Returns(Result.Success<IReadOnlyList<Track>>(tracks));
        _spotify.GetTracksAsync(Arg.Any<IReadOnlyList<string>>())
            .Returns(call => Result.Success<IReadOnlyList<Track>>([.. tracks.Where(t => call.Arg<IReadOnlyList<string>>().Contains(t.Identifier))]));
    }

    [Fact]
    public async Task Handle_CreatesAPrivatePartyOnlyQuiz_WithoutAnyCredit()
    {
        var result = await _handler.Handle(new CreatePartyFromPlaylistCommand { PlaylistUrl = PlaylistUrl });

        result.IsSuccess.Should().BeTrue();
        result.Value.Reused.Should().BeFalse();
        result.Value.SongCount.Should().Be(Hits.Length);

        var quiz = await _context.Quizzes.Include(q => q.Sections).ThenInclude(s => s.Questions).SingleAsync();
        quiz.IsPartyOnly.Should().BeTrue();
        quiz.OwnerId.Should().Be(_userId);
        quiz.Title.Should().Be("80-talsfest");
        quiz.PublicationStatus.Should().Be(Domain.Enums.PublicationStatus.Draft);
        quiz.Sections.Should().HaveCount(2, "a final round is split off so the double-points final applies");
        quiz.Sections.Sum(s => s.Questions.Count).Should().Be(Hits.Length);
    }

    [Fact]
    public async Task Handle_SamePlaylistAgain_ReusesTheRecentParty()
    {
        var first = await _handler.Handle(new CreatePartyFromPlaylistCommand { PlaylistUrl = PlaylistUrl });
        var second = await _handler.Handle(new CreatePartyFromPlaylistCommand { PlaylistUrl = PlaylistId });

        second.Value.QuizId.Should().Be(first.Value.QuizId);
        second.Value.Reused.Should().BeTrue();
        (await _context.Quizzes.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Handle_TooFewSongsWithPreviews_IsRefused()
    {
        UsePlaylist(Hits.Length, withPreviews: 5);

        var result = await _handler.Handle(new CreatePartyFromPlaylistCommand { PlaylistUrl = PlaylistUrl });

        result.ApplicationError.Should().Be(PartyErrors.NotEnoughSongs);
        (await _context.Quizzes.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShortPlaylist_IsRefused()
    {
        UsePlaylist(6, withPreviews: 6);

        var result = await _handler.Handle(new CreatePartyFromPlaylistCommand { PlaylistUrl = PlaylistUrl });

        result.ApplicationError.Should().Be(PartyErrors.NotEnoughSongs);
    }

    [Fact]
    public async Task Handle_InvalidUrl_IsRefused()
    {
        var result = await _handler.Handle(new CreatePartyFromPlaylistCommand { PlaylistUrl = "https://example.com" });

        result.ApplicationError.Should().Be(SpotifyErrors.InvalidPlaylistUrl);
    }

    [Fact]
    public async Task Handle_RequiresAnAccount()
    {
        _currentUser.IsAuthenticated.Returns(false);
        _currentUser.UserId.Returns((Guid?)null);

        var result = await _handler.Handle(new CreatePartyFromPlaylistCommand { PlaylistUrl = PlaylistUrl });

        result.ApplicationError.Should().Be(UserErrors.Unauthorized);
    }

    [Fact]
    public async Task Handle_RateLimited_IsRefused()
    {
        _rateLimit.TryAcquire(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>()).Returns(false);

        var result = await _handler.Handle(new CreatePartyFromPlaylistCommand { PlaylistUrl = PlaylistUrl });

        result.ApplicationError.Should().Be(PartyErrors.RateLimited);
    }
}
