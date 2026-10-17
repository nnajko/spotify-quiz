using System.Collections.ObjectModel;

using Application.Common.Interfaces;
using Application.Features.Quizzes.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Quizzes.Queries;

/// <summary>"Nästa quiz" suggestions after a solo round.</summary>
public sealed class GetNextQuizzesQueryTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private int _songNumber;

    public void Dispose() => _context.Dispose();

    private GetNextQuizzesQueryHandler Handler() => new(_context, Substitute.For<ICacheService>(), _currentUser);

    private Quiz AddMusic(
        string title,
        (string Artist, int Year)[] songs,
        PublicationStatus status = PublicationStatus.Approved,
        bool partyOnly = false,
        QuizStyle style = QuizStyle.Classic,
        int ratingCount = 0,
        double? ratingAverage = null)
    {
        var questions = songs.Select((s, i) =>
        {
            var n = ++_songNumber;
            var song = new Song
            {
                Identifier = $"track{n}",
                Title = $"Låt {n}",
                Artist = s.Artist,
                Year = s.Year,
                IsYearReliable = true,
                PreviewUrl = $"https://audio-ssl.itunes.apple.com/{n}.m4a"
            };
            _context.Songs.Add(song);
            return new Question { SongId = song.Id, SongQuestion = "Fråga", SongAnswer = "Svar", Order = i };
        }).ToList();

        return Save(new Quiz
        {
            Title = title,
            Description = "Beskrivning",
            DecisiveQuestion = "Fråga",
            DecisiveAnswer = "Svar",
            Kind = QuizKind.Music,
            Style = style,
            PublicationStatus = status,
            IsPartyOnly = partyOnly,
            RatingCount = ratingCount,
            RatingAverage = ratingAverage,
            Sections = new Collection<Section>
            {
                new() { Title = "Omgång 1", Description = string.Empty, Questions = new Collection<Question>(questions) }
            }
        });
    }

    private Quiz AddTrivia(string title, string topic) => Save(new Quiz
    {
        Title = title,
        Description = "Beskrivning",
        DecisiveQuestion = "Fråga",
        DecisiveAnswer = "Svar",
        Kind = QuizKind.Trivia,
        Topic = topic,
        PublicationStatus = PublicationStatus.Approved
    });

    private Quiz Save(Quiz quiz)
    {
        _context.Quizzes.Add(quiz);
        _context.SaveChanges();
        return quiz;
    }

    private static readonly (string, int)[] EightiesPop = [("ABBA", 1980), ("Roxette", 1986), ("Europe", 1986), ("Gyllene Tider", 1982)];

    [Fact]
    public async Task Music_prefers_shared_artists_and_decades_over_unrelated_popular_quizzes()
    {
        var played = AddMusic("80-tal", EightiesPop);
        AddMusic("Populär men annan", [("Avicii", 2013), ("Zara Larsson", 2016)], ratingCount: 50, ratingAverage: 4.9);
        var similar = AddMusic("Mer 80-tal", [("Roxette", 1989), ("ABBA", 1981), ("Europe", 1988)]);

        var result = await Handler().Handle(new GetNextQuizzesQuery(played.Id));

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(i => i.Id).First().Should().Be(similar.Id);
        result.Value.Items.Should().NotContain(i => i.Id == played.Id);
    }

    [Fact]
    public async Task Leaves_out_drafts_party_quizzes_and_other_kinds_and_fills_with_popular_ones()
    {
        var played = AddMusic("80-tal", EightiesPop);
        AddMusic("Utkast", EightiesPop, status: PublicationStatus.Draft);
        AddMusic("Party", EightiesPop, partyOnly: true);
        AddTrivia("Frågesport", "Sverige");
        var unrelated = AddMusic("Annat", [("Avicii", 2013)]);

        var result = await Handler().Handle(new GetNextQuizzesQuery(played.Id));

        result.Value.Items.Select(i => i.Id).Should().Equal(unrelated.Id);
    }

    [Fact]
    public async Task Returns_at_most_three()
    {
        var played = AddMusic("80-tal", EightiesPop);
        for (var i = 0; i < 6; i++)
        {
            AddMusic($"Quiz {i}", EightiesPop);
        }

        var result = await Handler().Handle(new GetNextQuizzesQuery(played.Id));

        result.Value.Items.Should().HaveCount(GetNextQuizzesQueryHandler.MaxItems);
    }

    [Fact]
    public async Task Trivia_matches_topic_words()
    {
        var played = AddTrivia("Rymden runt", "Rymden och planeterna");
        AddTrivia("Fotboll", "Svensk fotboll");
        var space = AddTrivia("Planeterna", "Planeterna i solsystemet");

        var result = await Handler().Handle(new GetNextQuizzesQuery(played.Id));

        result.Value.Items.Select(i => i.Id).First().Should().Be(space.Id);
    }

    [Fact]
    public async Task Skips_quizzes_the_signed_in_player_has_already_played()
    {
        var userId = Guid.NewGuid();
        _currentUser.UserId.Returns(userId);
        var played = AddMusic("80-tal", EightiesPop);
        var seen = AddMusic("Mer 80-tal", EightiesPop);
        var fresh = AddMusic("Annat", [("Avicii", 2013)]);
        _context.QuizScores.Add(new QuizScore { QuizId = seen.Id, UserId = userId, Points = 5, MaxPoints = 10, Plays = 1 });
        await _context.SaveChangesAsync();

        var result = await Handler().Handle(new GetNextQuizzesQuery(played.Id));

        result.Value.Items.Select(i => i.Id).Should().Equal(fresh.Id);
    }

    [Fact]
    public async Task Unknown_quiz_without_kind_is_not_found_but_with_kind_suggests_popular()
    {
        var other = AddMusic("Annat", [("Avicii", 2013)]);

        var withoutKind = await Handler().Handle(new GetNextQuizzesQuery(Guid.NewGuid()));
        var withKind = await Handler().Handle(new GetNextQuizzesQuery(Guid.NewGuid(), QuizKind.Music));

        withoutKind.ApplicationError.Should().Be(QuizErrors.NotFound);
        withKind.Value.Items.Select(i => i.Id).Should().Equal(other.Id);
    }

    [Fact]
    public void Keywords_ignore_short_and_filler_words()
    {
        GetNextQuizzesQueryHandler.Keywords("Frågesport om Rymden och planeterna")
            .Should().BeEquivalentTo(["rymden", "planeterna"]);
    }
}
