using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Seasons.Commands;
using Application.Features.Seasons.Queries;
using Application.Tests.Features.DailyChallenges;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;
using Domain.Events;

using FluentAssertions;

using Infrastructure.Jobs;

using NSubstitute;

using Xunit;

namespace Application.Tests.Features.Seasons;

public sealed class SeasonTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly TestTimeProvider _time = new(Now);
    private readonly ICurrentUser _admin = Substitute.For<ICurrentUser>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();

    public SeasonTests()
    {
        _admin.IsAdmin.Returns(true);
        _admin.UserId.Returns(Guid.NewGuid());
        _user.IsAdmin.Returns(false);
    }

    public void Dispose() => _context.Dispose();

    private Quiz AddQuiz(string title, PublicationStatus status)
    {
        var quiz = new Quiz
        {
            Title = title,
            Description = "Beskrivning",
            DecisiveQuestion = "Q",
            DecisiveAnswer = "A",
            PublicationStatus = status
        };
        _context.Quizzes.Add(quiz);
        return quiz;
    }

    private void AddToSeason(string slug, Quiz quiz, int order) =>
        _context.SeasonQuizzes.Add(new SeasonQuiz { SeasonSlug = slug, QuizId = quiz.Id, SortOrder = order, AddedOnUtc = Now });

    private Task<SharedKernel.Result<IReadOnlyList<Application.Features.Seasons.AdminSeasonQuizDto>>> Set(
        string slug, ICurrentUser user, params Guid[] ids) =>
        new SetSeasonQuizzesCommandHandler(_context, user, _time, Substitute.For<ICacheInvalidationService>()).Handle(new SetSeasonQuizzesCommand { Slug = slug, QuizIds = ids });

    [Fact]
    public async Task Public_list_shows_only_published_quizzes_in_order()
    {
        var second = AddQuiz("Andra", PublicationStatus.Approved);
        var first = AddQuiz("Första", PublicationStatus.Approved);
        var pending = AddQuiz("Granskas", PublicationStatus.PendingApproval);
        AddToSeason("julquiz", second, 1);
        AddToSeason("julquiz", first, 0);
        AddToSeason("julquiz", pending, 2);
        AddToSeason("midsommarquiz", AddQuiz("Annan säsong", PublicationStatus.Approved), 0);
        await _context.SaveChangesAsync();

        var result = await new GetSeasonQuizzesQueryHandler(_context, Substitute.For<ICacheService>()).Handle(new GetSeasonQuizzesQuery("julquiz"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(q => q.Title).Should().Equal("Första", "Andra");
        result.Value[0].CreatorName.Should().Be("Quizlas");
    }

    [Fact]
    public async Task Public_list_rejects_unknown_season()
    {
        var result = await new GetSeasonQuizzesQueryHandler(_context, Substitute.For<ICacheService>()).Handle(new GetSeasonQuizzesQuery("paskquiz"));

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Code.Should().Be("Season.NotFound");
    }

    [Fact]
    public async Task Admin_overview_lists_every_season_with_counts()
    {
        AddToSeason("julquiz", AddQuiz("A", PublicationStatus.Approved), 0);
        AddToSeason("julquiz", AddQuiz("B", PublicationStatus.PendingApproval), 1);
        await _context.SaveChangesAsync();

        var result = await new GetAdminSeasonsQueryHandler(_context, _admin).Handle(new GetAdminSeasonsQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(s => s.Slug).Should().Contain(["julquiz", "nyarsquiz", "melodifestivalen-quiz", "midsommarquiz", "studentquiz"]);
        var jul = result.Value.Single(s => s.Slug == "julquiz");
        jul.QuizCount.Should().Be(2);
        jul.PublishedCount.Should().Be(1);
    }

    [Fact]
    public async Task Saving_replaces_the_list_in_the_given_order()
    {
        var a = AddQuiz("A", PublicationStatus.Approved);
        var b = AddQuiz("B", PublicationStatus.Approved);
        var c = AddQuiz("C", PublicationStatus.Approved);
        AddToSeason("julquiz", a, 0);
        AddToSeason("julquiz", b, 1);
        await _context.SaveChangesAsync();

        var result = await Set("julquiz", _admin, c.Id, a.Id);

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(q => q.Title).Should().Equal("C", "A");
        result.Value.Select(q => q.SortOrder).Should().Equal(0, 1);
        _context.SeasonQuizzes.Should().HaveCount(2);
    }

    [Fact]
    public async Task Saving_rejects_new_unpublished_quizzes_but_keeps_existing_ones_waiting_for_review()
    {
        var pendingOnList = AddQuiz("På listan", PublicationStatus.PendingApproval);
        var draft = AddQuiz("Utkast", PublicationStatus.Draft);
        AddToSeason("julquiz", pendingOnList, 0);
        await _context.SaveChangesAsync();

        var keep = await Set("julquiz", _admin, pendingOnList.Id);
        var add = await Set("julquiz", _admin, pendingOnList.Id, draft.Id);

        keep.IsSuccess.Should().BeTrue();
        add.IsFailure.Should().BeTrue();
        add.ApplicationError.Code.Should().Be("Season.QuizNotPublished");
    }

    [Fact]
    public async Task Saving_validates_season_duplicates_missing_quizzes_and_admin()
    {
        var a = AddQuiz("A", PublicationStatus.Approved);
        await _context.SaveChangesAsync();

        (await Set("paskquiz", _admin, a.Id)).ApplicationError.Code.Should().Be("Season.NotFound");
        (await Set("julquiz", _admin, a.Id, a.Id)).ApplicationError.Code.Should().Be("Season.DuplicateQuiz");
        (await Set("julquiz", _admin, a.Id, Guid.NewGuid())).ApplicationError.Code.Should().Be("Season.QuizNotFound");
        (await Set("julquiz", _user, a.Id)).IsFailure.Should().BeTrue();
        (await Set("julquiz", _admin, Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()).ToArray()))
            .ApplicationError.Code.Should().Be("Season.TooManyQuizzes");
    }

    [Fact]
    public async Task Admin_generation_published_immediately_is_approved_and_appended_to_the_season()
    {
        AddToSeason("julquiz", AddQuiz("Befintlig", PublicationStatus.Approved), 4);
        await _context.SaveChangesAsync();
        var reviewer = Guid.NewGuid();
        var quiz = new Quiz { Title = "Ny", Description = "D", DecisiveQuestion = "Q", DecisiveAnswer = "A" };

        await AdminGenerationOutcome.ApplyAsync(_context, quiz, new QuizGenerationExtras
        {
            AddToSeason = "julquiz",
            PublishImmediately = true,
            ReviewerId = reviewer
        }, Now);

        quiz.PublicationStatus.Should().Be(PublicationStatus.Approved);
        quiz.ReviewedById.Should().Be(reviewer);
        quiz.ReviewedAt.Should().Be(Now);
        quiz.DomainEvents.Should().BeEmpty();
        _context.SeasonQuizzes.Local.Should().ContainSingle(s => s.QuizId == quiz.Id && s.SortOrder == 5);
    }

    [Fact]
    public async Task Admin_generation_for_a_season_without_publishing_goes_to_review()
    {
        var quiz = new Quiz { Title = "Ny", Description = "D", DecisiveQuestion = "Q", DecisiveAnswer = "A" };

        await AdminGenerationOutcome.ApplyAsync(_context, quiz, new QuizGenerationExtras { AddToSeason = "midsommarquiz" }, Now);

        quiz.PublicationStatus.Should().Be(PublicationStatus.PendingApproval);
        quiz.DomainEvents.Should().ContainSingle(e => e is QuizSubmittedForReviewDomainEvent);
        _context.SeasonQuizzes.Local.Should().ContainSingle(s => s.SeasonSlug == "midsommarquiz" && s.SortOrder == 0);
    }

    [Fact]
    public async Task Generation_without_extras_or_season_keeps_a_draft()
    {
        var plain = new Quiz { Title = "Ny", Description = "D", DecisiveQuestion = "Q", DecisiveAnswer = "A" };
        var themedOnly = new Quiz { Title = "Ny", Description = "D", DecisiveQuestion = "Q", DecisiveAnswer = "A" };

        await AdminGenerationOutcome.ApplyAsync(_context, plain, null, Now);
        await AdminGenerationOutcome.ApplyAsync(_context, themedOnly, new QuizGenerationExtras { Theme = "julquiz" }, Now);

        plain.PublicationStatus.Should().Be(PublicationStatus.Draft);
        themedOnly.PublicationStatus.Should().Be(PublicationStatus.Draft);
        _context.SeasonQuizzes.Local.Should().BeEmpty();
    }
}
