using Application.Common.Interfaces;
using Application.Features.Collections;
using Application.Features.Collections.Commands;
using Application.Features.Collections.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using FluentValidation.TestHelper;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Collections;

public sealed class CollectionTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly ICurrentUser _admin = Substitute.For<ICurrentUser>();
    private readonly ICacheService _cache = Substitute.For<ICacheService>();

    public CollectionTests()
    {
        _admin.IsAdmin.Returns(true);
    }

    private async Task<Tag> AddTagAsync(string slug, bool isActive = true, bool isCollection = false, int approvedQuizzes = 0, int draftQuizzes = 0)
    {
        var tag = new Tag
        {
            Slug = slug,
            Name = slug,
            IsActive = isActive,
            IsCollection = isCollection,
            CollectionTitleSv = isCollection ? $"{slug} sv" : null,
            CollectionTitleEn = isCollection ? $"{slug} en" : null,
            CollectionIntroSv = isCollection ? "Intro sv" : null,
            CollectionIntroEn = isCollection ? "Intro en" : null
        };
        for (var i = 0; i < approvedQuizzes + draftQuizzes; i++)
        {
            tag.Quizzes.Add(new Quiz
            {
                Title = $"Quiz {i}",
                Description = "d",
                DecisiveQuestion = "q",
                DecisiveAnswer = "a",
                PublicationStatus = i < approvedQuizzes ? PublicationStatus.Approved : PublicationStatus.Draft
            });
        }
        _context.Tags.Add(tag);
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return tag;
    }

    [Fact]
    public async Task GetCollections_ReturnsOnlyActiveCollections_InSortOrder_WithApprovedCounts()
    {
        var second = await AddTagAsync("eighties", isCollection: true, approvedQuizzes: 2, draftQuizzes: 3);
        second.CollectionSortOrder = 2;
        var first = await AddTagAsync("eurovision", isCollection: true, approvedQuizzes: 1);
        first.CollectionSortOrder = 1;
        await AddTagAsync("plain-tag");
        await AddTagAsync("inactive", isActive: false, isCollection: true);
        await _context.SaveChangesAsync();

        var result = await new GetCollectionsQueryHandler(_context, _cache).Handle(new GetCollectionsQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(c => c.Slug).Should().Equal("eurovision", "eighties");
        result.Value.Single(c => c.Slug == "eighties").QuizCount.Should().Be(2);
    }

    [Theory]
    [InlineData("plain-tag")]
    [InlineData("inactive")]
    [InlineData("missing")]
    [InlineData("")]
    public async Task GetCollectionBySlug_ReturnsNotFound_ForNonCollections(string slug)
    {
        await AddTagAsync("plain-tag");
        await AddTagAsync("inactive", isActive: false, isCollection: true);

        var result = await new GetCollectionBySlugQueryHandler(_context, _cache).Handle(new GetCollectionBySlugQuery(slug));

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(CollectionErrors.NotFound);
    }

    [Fact]
    public async Task GetCollectionBySlug_IsCaseInsensitive()
    {
        await AddTagAsync("eighties", isCollection: true);

        var result = await new GetCollectionBySlugQueryHandler(_context, _cache).Handle(new GetCollectionBySlugQuery(" Eighties "));

        result.IsSuccess.Should().BeTrue();
        result.Value.TitleSv.Should().Be("eighties sv");
    }

    [Fact]
    public async Task UpdateTagCollection_SavesMetadataAndInvalidatesCache()
    {
        var tag = await AddTagAsync("eighties");
        var handler = new UpdateTagCollectionCommandHandler(_context, _admin, _cache);

        var result = await handler.Handle(new UpdateTagCollectionCommand
        {
            TagId = tag.Id,
            IsCollection = true,
            TitleSv = "  80-talet  ",
            TitleEn = "The 80s",
            IntroSv = "Intro",
            IntroEn = "Intro",
            SortOrder = 3
        });

        result.IsSuccess.Should().BeTrue();
        result.Value.TitleSv.Should().Be("80-talet");
        tag.IsCollection.Should().BeTrue();
        tag.CollectionSortOrder.Should().Be(3);
        _cache.Received(1).RemoveByPrefix(CollectionCacheKeys.Prefix);
    }

    [Fact]
    public async Task UpdateTagCollection_RejectsNonAdmins()
    {
        var tag = await AddTagAsync("eighties");
        var user = Substitute.For<ICurrentUser>();

        var result = await new UpdateTagCollectionCommandHandler(_context, user, _cache)
            .Handle(new UpdateTagCollectionCommand { TagId = tag.Id, IsCollection = true });

        result.ApplicationError.Should().Be(UserErrors.NotAuthorized);
        tag.IsCollection.Should().BeFalse();
    }

    [Fact]
    public void Validator_RequiresCopyInBothLanguages_OnlyForCollections()
    {
        var validator = new UpdateTagCollectionCommandValidator();

        validator.TestValidate(new UpdateTagCollectionCommand { TagId = Guid.NewGuid(), IsCollection = true, TitleSv = "x" })
            .ShouldHaveValidationErrorFor(x => x.TitleEn);
        validator.TestValidate(new UpdateTagCollectionCommand { TagId = Guid.NewGuid(), IsCollection = false })
            .ShouldNotHaveAnyValidationErrors();
        validator.TestValidate(new UpdateTagCollectionCommand
        {
            TagId = Guid.NewGuid(),
            IsCollection = true,
            TitleSv = "x",
            TitleEn = "x",
            IntroSv = new string('a', UpdateTagCollectionCommandValidator.MaxIntroLength + 1),
            IntroEn = "x"
        }).ShouldHaveValidationErrorFor(x => x.IntroSv);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
