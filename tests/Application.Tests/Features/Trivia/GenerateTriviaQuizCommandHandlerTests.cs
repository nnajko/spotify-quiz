using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Trivia.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Trivia;

public sealed class GenerateTriviaQuizCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly IJobTrigger _jobTrigger = Substitute.For<IJobTrigger>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ICreditService _creditService = Substitute.For<ICreditService>();
    private readonly IJobStatusService _jobStatusService = Substitute.For<IJobStatusService>();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly GenerateTriviaQuizCommandHandler _handler;

    public GenerateTriviaQuizCommandHandlerTests()
    {
        _currentUser.UserId.Returns(_userId);
        _currentUser.IsAuthenticated.Returns(true);
        _creditService.CanGenerateQuizAsync(_userId, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        _creditService.UseCreditAsync(_userId, Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => Result.Success(new Credit { UserId = _userId, ExpiresAt = DateTimeOffset.UtcNow.AddYears(1), Source = "test" }));
        _creditService.GetMaxSongsPerQuizAsync(_userId, Arg.Any<CancellationToken>()).Returns(QuizSongLimits.PaidTierMax);
        _jobTrigger.TriggerGenerateTriviaQuizJob(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<Guid?>(), Arg.Any<QuizStyle>(), Arg.Any<QuizGenerationExtras?>())
            .Returns("job");

        _handler = new GenerateTriviaQuizCommandHandler(_context, _jobTrigger, _currentUser, _creditService, _jobStatusService);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Handle_ChargesACreditAndStartsTheJobWithTheChosenLength()
    {
        var result = await _handler.Handle(new GenerateTriviaQuizCommand { Topic = "  Sverige  ", Length = QuizLength.Long });

        result.IsSuccess.Should().BeTrue();
        await _creditService.Received(1).UseCreditAsync(_userId, result.Value.QuizId!.Value, Arg.Any<int>(), Arg.Any<CancellationToken>());
        await _jobTrigger.Received(1).TriggerGenerateTriviaQuizJob(
            result.Value.QuizId.Value, "Sverige", QuizSongLimits.LongLength, _userId, QuizStyle.Nerdy, null);
    }

    [Fact]
    public void Trivia_IsAlwaysNerdy()
    {
        GenerateTriviaQuizCommand.TriviaStyle.Should().Be(QuizStyle.Nerdy);
    }

    [Fact]
    public async Task Handle_FreeTierUser_GetsTheSmallerCap()
    {
        _creditService.GetMaxSongsPerQuizAsync(_userId, Arg.Any<CancellationToken>()).Returns(QuizSongLimits.FreeTierMax);

        await _handler.Handle(new GenerateTriviaQuizCommand { Topic = "Film", Length = QuizLength.Long });

        await _jobTrigger.Received(1).TriggerGenerateTriviaQuizJob(
            Arg.Any<Guid>(), "Film", QuizSongLimits.FreeTierMax, _userId, Arg.Any<QuizStyle>(), Arg.Any<QuizGenerationExtras?>());
    }

    [Fact]
    public async Task Handle_TopicOnTheWordList_IsRefusedBeforeAnyCreditIsUsed()
    {
        _context.ModerationTerms.Add(new ModerationTerm { Term = "förbjudetord", Kind = ModerationTermKind.Deny });
        await _context.SaveChangesAsync();

        var result = await _handler.Handle(new GenerateTriviaQuizCommand { Topic = "Allt om förbjudetord" });

        result.ApplicationError.Should().Be(TriviaErrors.TopicNotAllowed);
        await _creditService.DidNotReceiveWithAnyArgs().UseCreditAsync(default, default, default, default);
    }

    [Fact]
    public async Task Handle_AdminOptionsFromANormalUser_AreRefused()
    {
        var result = await _handler.Handle(new GenerateTriviaQuizCommand { Topic = "Sverige", PublishImmediately = true });

        result.ApplicationError.Should().Be(UserErrors.NotAuthorized);
    }

    [Fact]
    public async Task Handle_Admin_PaysNothing()
    {
        _currentUser.IsAdmin.Returns(true);

        var result = await _handler.Handle(new GenerateTriviaQuizCommand { Topic = "Sverige", SystemOwned = true });

        result.IsSuccess.Should().BeTrue();
        await _creditService.DidNotReceiveWithAnyArgs().UseCreditAsync(default, default, default, default);
        await _jobTrigger.Received(1).TriggerGenerateTriviaQuizJob(
            Arg.Any<Guid>(), "Sverige", Arg.Any<int>(), null, Arg.Any<QuizStyle>(), Arg.Any<QuizGenerationExtras?>());
    }

    [Fact]
    public async Task Handle_Anonymous_IsRefused()
    {
        _currentUser.IsAuthenticated.Returns(false);
        _currentUser.UserId.Returns((Guid?)null);

        var result = await _handler.Handle(new GenerateTriviaQuizCommand { Topic = "Sverige" });

        result.ApplicationError.Should().Be(UserErrors.Unauthorized);
    }
}
