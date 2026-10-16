using Application.Common.Interfaces;
using Application.Features.Party.Commands;
using Application.Tests.Features.DailyChallenges;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Party;

public sealed class CreateLibraryPartyCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IRateLimitService _rateLimit = Substitute.For<IRateLimitService>();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly CreateLibraryPartyCommandHandler _handler;
    private int _songNumber;

    public CreateLibraryPartyCommandHandlerTests()
    {
        _currentUser.UserId.Returns(_userId);
        _currentUser.IsAuthenticated.Returns(true);
        _rateLimit.TryAcquire(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>()).Returns(true);
        _handler = new CreateLibraryPartyCommandHandler(_context, _currentUser, _rateLimit, new TestTimeProvider(new DateTimeOffset(2026, 10, 16, 12, 0, 0, TimeSpan.Zero)));
    }

    public void Dispose() => _context.Dispose();

    private Song AddSong(int year, bool reliable = true, bool preview = true, string? artist = null, string? title = null)
    {
        var n = ++_songNumber;
        var song = new Song
        {
            Identifier = $"track{n}",
            Title = title ?? $"Låt nummer {n} {Guid.NewGuid():N}",
            Artist = artist ?? $"Artist {n} {Guid.NewGuid():N}",
            Year = year,
            IsYearReliable = reliable,
            PreviewUrl = preview ? $"https://p.scdn.co/{n}.mp3" : null
        };
        _context.Songs.Add(song);
        return song;
    }

    private async Task<List<Song>> PartySongsAsync(Guid quizId)
    {
        var quiz = await _context.Quizzes
            .Include(q => q.Sections).ThenInclude(s => s.Questions)
            .SingleAsync(q => q.Id == quizId)
            .ConfigureAwait(false);
        var songIds = quiz.Sections.SelectMany(s => s.Questions).Select(q => q.SongId).ToList();
        return await _context.Songs.Where(s => songIds.Contains(s.Id)).ToListAsync().ConfigureAwait(false);
    }

    [Fact]
    public async Task Handle_PicksDistinctSongsWithPreviews_AsAPrivateParty()
    {
        for (var i = 0; i < 40; i++)
        {
            AddSong(1980 + (i % 30), preview: i % 4 != 0);
        }

        await _context.SaveChangesAsync();

        var result = await _handler.Handle(new CreateLibraryPartyCommand { Length = QuizLength.Short });

        result.IsSuccess.Should().BeTrue();
        result.Value.SongCount.Should().Be(10);
        var quiz = await _context.Quizzes.SingleAsync();
        quiz.IsPartyOnly.Should().BeTrue();
        quiz.OwnerId.Should().Be(_userId);
        quiz.Title.Should().Be("Party – blandat");
        quiz.SourcePlaylistIds.Should().BeNull();
        quiz.PublicationStatus.Should().Be(PublicationStatus.Draft);

        var songs = await PartySongsAsync(quiz.Id);
        songs.Should().HaveCount(10).And.OnlyHaveUniqueItems(s => s.Id);
        songs.Should().OnlyContain(s => s.PreviewUrl != null);
    }

    [Fact]
    public async Task Handle_Decade_UsesOnlySongsWithAReliableYearInThatDecade()
    {
        for (var i = 0; i < 20; i++)
        {
            AddSong(1980 + (i % 10));
            AddSong(1985, reliable: false);
            AddSong(1995);
        }

        await _context.SaveChangesAsync();

        var result = await _handler.Handle(new CreateLibraryPartyCommand { Decade = 1980, Length = QuizLength.Medium });

        result.IsSuccess.Should().BeTrue();
        var songs = await PartySongsAsync(result.Value.QuizId);
        songs.Should().HaveCount(15);
        songs.Should().OnlyContain(s => s.IsYearReliable && s.Year >= 1980 && s.Year <= 1989);
        (await _context.Quizzes.SingleAsync()).Title.Should().Be("Party – 80-tal");
    }

    [Fact]
    public async Task Handle_SpreadsArtists_WhenThereAreEnoughDifferentOnes()
    {
        for (var i = 0; i < 30; i++)
        {
            AddSong(1990, artist: "ABBA");
        }

        for (var i = 0; i < 12; i++)
        {
            AddSong(1990);
        }

        await _context.SaveChangesAsync();

        // The 40-song random sample keeps at least ten of the twelve other artists.
        var result = await _handler.Handle(new CreateLibraryPartyCommand { Length = QuizLength.Short });

        result.IsSuccess.Should().BeTrue();
        var songs = await PartySongsAsync(result.Value.QuizId);
        songs.Count(s => s.Artist == "ABBA").Should().BeLessThanOrEqualTo(1);
    }

    [Fact]
    public void PickSpread_FillsUpWithRepeatedArtists_ButNeverNearDuplicateTitles()
    {
        var songs = new List<Song>
        {
            new() { Identifier = "1", Title = "Waterloo", Artist = "ABBA" },
            new() { Identifier = "2", Title = "Waterloo - Remastered", Artist = "Someone Else" },
            new() { Identifier = "3", Title = "Mamma Mia", Artist = "ABBA" },
            new() { Identifier = "4", Title = "Take On Me", Artist = "a-ha" }
        };

        var picked = CreateLibraryPartyCommandHandler.PickSpread(songs, 4);

        picked.Select(s => s.Identifier).Should().Equal("1", "4", "3");
    }

    [Fact]
    public async Task Handle_EveryStartIsAFreshParty()
    {
        for (var i = 0; i < 20; i++)
        {
            AddSong(2000 + (i % 10));
        }

        await _context.SaveChangesAsync();

        var first = await _handler.Handle(new CreateLibraryPartyCommand { Length = QuizLength.Short });
        var second = await _handler.Handle(new CreateLibraryPartyCommand { Length = QuizLength.Short });

        second.Value.QuizId.Should().NotBe(first.Value.QuizId);
        second.Value.Reused.Should().BeFalse();
        (await _context.Quizzes.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Handle_TooFewSongs_IsRefusedWithAClearError()
    {
        for (var i = 0; i < 5; i++)
        {
            AddSong(1970);
        }

        await _context.SaveChangesAsync();

        var result = await _handler.Handle(new CreateLibraryPartyCommand { Decade = 1970 });

        result.ApplicationError.Should().Be(PartyErrors.NotEnoughLibrarySongs);
        (await _context.Quizzes.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData(1985)]
    [InlineData(1890)]
    [InlineData(2030)]
    public async Task Handle_InvalidDecade_IsRefused(int decade)
    {
        var result = await _handler.Handle(new CreateLibraryPartyCommand { Decade = decade });

        result.ApplicationError.Should().Be(PartyErrors.InvalidDecade);
    }

    [Fact]
    public async Task Handle_RateLimited_IsRefused()
    {
        _rateLimit.TryAcquire(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>()).Returns(false);

        var result = await _handler.Handle(new CreateLibraryPartyCommand());

        result.ApplicationError.Should().Be(PartyErrors.RateLimited);
        _rateLimit.Received(1).TryAcquire("party-create", _userId.ToString(), 10, 60);
    }

    [Fact]
    public async Task Handle_RequiresAnAccount()
    {
        _currentUser.IsAuthenticated.Returns(false);
        _currentUser.UserId.Returns((Guid?)null);

        var result = await _handler.Handle(new CreateLibraryPartyCommand());

        result.ApplicationError.Should().Be(UserErrors.Unauthorized);
    }

    [Theory]
    [InlineData(1960, "Party – 60-tal")]
    [InlineData(2000, "Party – 00-tal")]
    [InlineData(2010, "Party – 10-tal")]
    public void Title_NamesTheDecade(int decade, string expected) =>
        CreateLibraryPartyCommandHandler.Title(decade).Should().Be(expected);
}
