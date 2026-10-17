using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.Party;
using Application.Features.Party.Queries;
using Application.Features.Quizzes.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Party;

public sealed class PartyRoundAndDecadesTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();

    public void Dispose() => _context.Dispose();

    private static QuizDto MusicQuiz(bool partyOnly) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Quiz",
        Description = string.Empty,
        DecisiveQuestion = string.Empty,
        DecisiveAnswer = string.Empty,
        IsPartyOnly = partyOnly,
        PublicationStatus = "Draft",
        Sections = [new SectionDto
        {
            Id = Guid.NewGuid(),
            Title = "Party",
            Description = string.Empty,
            Questions = [.. Enumerable.Range(0, 8).Select(i => new QuestionDto
            {
                Id = Guid.NewGuid(),
                SongId = Guid.NewGuid(),
                Question = string.Empty,
                Answer = string.Empty,
                Song = new SongDto
                {
                    Id = Guid.NewGuid(),
                    Identifier = $"t{i}",
                    Title = $"Song number {i} {Guid.NewGuid():N}",
                    Artist = $"Artist {i} {Guid.NewGuid():N}",
                    Album = "A",
                    Year = 1990,
                    PreviewUrl = $"https://p.scdn.co/{i}.mp3"
                }
            })]
        }]
    };

    private static GetPartyRoundQueryHandler RoundHandler(QuizDto quiz)
    {
        var getQuiz = Substitute.For<IQueryHandler<GetQuizQuery, QuizDto>>();
        getQuiz.Handle(Arg.Any<GetQuizQuery>(), Arg.Any<CancellationToken>()).Returns(Result.Success(quiz));
        var refresher = Substitute.For<IPreviewRefresher>();
        refresher.RefreshExpiringAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string?>());
        return new GetPartyRoundQueryHandler(getQuiz, refresher, TimeProvider.System);
    }

    [Fact]
    public async Task PartyRound_OrdinaryMusicQuiz_IsNotPlayedAsParty()
    {
        var result = await RoundHandler(MusicQuiz(partyOnly: false)).Handle(new GetPartyRoundQuery { QuizId = Guid.NewGuid() });

        result.ApplicationError.Should().Be(PartyErrors.NotAParty);
    }

    [Fact]
    public async Task PartyRound_Party_CanBeReplayedSolo()
    {
        var result = await RoundHandler(MusicQuiz(partyOnly: true)).Handle(new GetPartyRoundQuery { QuizId = Guid.NewGuid() });

        result.IsSuccess.Should().BeTrue();
        result.Value.Questions.Should().HaveCount(8);
    }

    [Fact]
    public async Task Decades_CountsReliableSongsWithPreviews_AndHidesThinDecades()
    {
        for (var i = 0; i < GetPartyDecadesQueryHandler.MinSongsPerDecade; i++)
        {
            Add(1980 + (i % 10));
        }

        for (var i = 0; i < 5; i++)
        {
            Add(1970);
            Add(1985, reliable: false);
            Add(1988, preview: false);
        }

        await _context.SaveChangesAsync();

        var result = await new GetPartyDecadesQueryHandler(_context, Substitute.For<ICacheService>()).Handle(new GetPartyDecadesQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.AllCount.Should().Be(GetPartyDecadesQueryHandler.MinSongsPerDecade + 10);
        result.Value.Decades.Should().Equal(new PartyDecadeDto(1980, GetPartyDecadesQueryHandler.MinSongsPerDecade));

        void Add(int year, bool reliable = true, bool preview = true) => _context.Songs.Add(new Song
        {
            Identifier = Guid.NewGuid().ToString("N"),
            Title = "T",
            Artist = "A",
            Year = year,
            IsYearReliable = reliable,
            PreviewUrl = preview ? "https://p.scdn.co/x.mp3" : null
        });
    }
}
