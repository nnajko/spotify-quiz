using System.Collections.ObjectModel;

using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Questions.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Questions.Commands;

// The successful swap reserves a regeneration slot with ExecuteUpdateAsync, which the in-memory
// provider can't run, so these tests cover the checks that happen before the reservation.
public sealed class ReplaceQuestionSongCommandHandlerTests : IDisposable
{
    private const string PlaylistId = "AAAAAAAAAAAAAAAAAAAAAA";

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IAiService _aiService = Substitute.For<IAiService>();
    private readonly ISpotifyApiService _spotify = Substitute.For<ISpotifyApiService>();
    private readonly IPreviewLookupService _previews = Substitute.For<IPreviewLookupService>();
    private readonly IQuizSettings _settings = Substitute.For<IQuizSettings>();
    private readonly ICacheInvalidationService _cache = Substitute.For<ICacheInvalidationService>();
    private readonly Guid _ownerId = Guid.NewGuid();
    private readonly ReplaceQuestionSongCommandHandler _handler;

    public ReplaceQuestionSongCommandHandlerTests()
    {
        _currentUser.UserId.Returns(_ownerId);
        _settings.RegenerationCap.Returns(5);
        _previews.LookupPreviewUrlAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<string?>(null));
        _handler = new ReplaceQuestionSongCommandHandler(_context, _currentUser, _aiService, _spotify, _previews, _settings, _cache);
    }

    private async Task<(Quiz Quiz, Question Question)> SeedQuizAsync(string? sourcePlaylistIds = PlaylistId, int regenerationsUsed = 0)
    {
        var song = new Song { Identifier = "in-quiz", Title = "T", Artist = "A", Album = "Al", Year = 2000 };
        _context.Songs.Add(song);
        var question = new Question { SongId = song.Id, SongQuestion = "Q?", SongAnswer = "A" };
        var quiz = new Quiz
        {
            Title = "Quiz",
            Description = "D",
            DecisiveQuestion = "DQ?",
            DecisiveAnswer = "1",
            OwnerId = _ownerId,
            SourcePlaylistIds = sourcePlaylistIds,
            RegenerationsUsed = regenerationsUsed,
            Sections = new Collection<Section>([
                new Section { Title = "S", Description = "SD", Questions = new Collection<Question>([question]) }
            ])
        };
        _context.Quizzes.Add(quiz);
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return (quiz, question);
    }

    [Fact]
    public async Task Handle_WhenCallerIsNotTheOwner_ReturnsNotFound()
    {
        var (quiz, question) = await SeedQuizAsync();
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await _handler.Handle(new ReplaceQuestionSongCommand { QuizId = quiz.Id, QuestionId = question.Id });

        result.ApplicationError.Should().Be(QuizErrors.NotFound);
    }

    [Fact]
    public async Task Handle_WhenQuestionIsNotInTheQuiz_ReturnsQuestionNotFound()
    {
        var (quiz, _) = await SeedQuizAsync();

        var result = await _handler.Handle(new ReplaceQuestionSongCommand { QuizId = quiz.Id, QuestionId = Guid.NewGuid() });

        result.ApplicationError.Should().Be(QuestionErrors.NotFound);
    }

    [Fact]
    public async Task Handle_WhenQuizHasNoSourcePlaylists_ReturnsNoSourcePlaylists()
    {
        var (quiz, question) = await SeedQuizAsync(sourcePlaylistIds: null);

        var result = await _handler.Handle(new ReplaceQuestionSongCommand { QuizId = quiz.Id, QuestionId = question.Id });

        result.ApplicationError.Should().Be(QuizErrors.NoSourcePlaylists);
        await _spotify.DidNotReceiveWithAnyArgs().GetPlaylistTracksAsync(default!);
    }

    [Fact]
    public async Task Handle_WhenRegenerationCapIsReached_ReturnsLimitReached()
    {
        var (quiz, question) = await SeedQuizAsync(regenerationsUsed: 5);

        var result = await _handler.Handle(new ReplaceQuestionSongCommand { QuizId = quiz.Id, QuestionId = question.Id });

        result.ApplicationError.Should().Be(QuizErrors.RegenerationLimitReached);
    }

    [Fact]
    public async Task Handle_WhenEveryPlaylistSongIsAlreadyInTheQuiz_ReturnsNoReplacementSongs()
    {
        var (quiz, question) = await SeedQuizAsync();
        _spotify.GetPlaylistTracksAsync(PlaylistId).Returns(Result.Success<IReadOnlyList<Track>>(
            [new Track { Identifier = "in-quiz", Title = "T", Artist = "A", Album = "Al", Year = 2000 }]));

        var result = await _handler.Handle(new ReplaceQuestionSongCommand { QuizId = quiz.Id, QuestionId = question.Id });

        result.ApplicationError.Should().Be(QuizErrors.NoReplacementSongs);
        await _aiService.DidNotReceiveWithAnyArgs().GenerateSingleQuestionAsync(default!, default!, default!, default, default, default);
    }

    [Fact]
    public async Task Handle_WhenSpotifyFails_ReturnsTheSpotifyError()
    {
        var (quiz, question) = await SeedQuizAsync();
        _spotify.GetPlaylistTracksAsync(PlaylistId).Returns(Result.Failure<IReadOnlyList<Track>>(SpotifyErrors.PlaylistNotFound));

        var result = await _handler.Handle(new ReplaceQuestionSongCommand { QuizId = quiz.Id, QuestionId = question.Id });

        result.ApplicationError.Should().Be(SpotifyErrors.PlaylistNotFound);
    }

    public void Dispose() => _context.Dispose();
}
