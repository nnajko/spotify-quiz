using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Quizzes;
using Application.Features.Users;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using Infrastructure.Services.Presence;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using SharedKernel;

using Xunit;

namespace Application.Tests.Features.Quizzes;

/// <summary>The "Ditt quiz är klart" email after a generation finishes.</summary>
public sealed class QuizReadyNotifierTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 10, 18, 12, 0, 0, TimeSpan.Zero);

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly IEmailService _email = Substitute.For<IEmailService>();
    private readonly InMemoryUserPresence _presence = new();
    private readonly TimeProvider _time = Substitute.For<TimeProvider>();
    private readonly QuizReadyNotifier _notifier;

    public QuizReadyNotifierTests()
    {
        _time.GetUtcNow().Returns(Now);
        _email.SendQuizReadyEmailAsync(default!, default!, default, default!, default!, default)
            .ReturnsForAnyArgs(Result.Success());
        _notifier = new QuizReadyNotifier(_context, _email, _presence, _time, NullLogger<QuizReadyNotifier>.Instance);
    }

    private async Task<User> AddUserAsync(bool quizReadyEmails = true)
    {
        var user = new User
        {
            Email = "anna@example.com",
            FirstName = "Anna",
            LastName = "A",
            PasswordHash = "x",
            QuizReadyEmails = quizReadyEmails
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return user;
    }

    private Task<Result> EmailSent(User user) =>
        _email.Received(1).SendQuizReadyEmailAsync(user.Email, user.FirstName, Arg.Any<Guid>(), "Svenska hits", "sv", Arg.Any<CancellationToken>());

    [Fact]
    public async Task SendsTheEmail_WhenTheOwnerHasLeftTheSite()
    {
        var user = await AddUserAsync();
        _presence.Touch(user.Id, Now.AddMinutes(-2));

        await _notifier.NotifyAsync(Guid.NewGuid(), "Svenska hits", user.Id, extras: null);

        await EmailSent(user);
    }

    [Fact]
    public async Task SkipsTheEmail_WhenTheOwnerIsStillOnTheSite()
    {
        var user = await AddUserAsync();
        _presence.Touch(user.Id, Now.AddSeconds(-5));

        await _notifier.NotifyAsync(Guid.NewGuid(), "Svenska hits", user.Id, extras: null);

        await _email.DidNotReceiveWithAnyArgs().SendQuizReadyEmailAsync(default!, default!, default, default!, default!, default);
    }

    [Fact]
    public async Task SkipsTheEmail_WhenTurnedOff()
    {
        var user = await AddUserAsync(quizReadyEmails: false);

        await _notifier.NotifyAsync(Guid.NewGuid(), "Svenska hits", user.Id, extras: null);

        await _email.DidNotReceiveWithAnyArgs().SendQuizReadyEmailAsync(default!, default!, default, default!, default!, default);
    }

    [Fact]
    public async Task SkipsTheEmail_ForOwnerlessAndAdminGenerations()
    {
        var user = await AddUserAsync();

        await _notifier.NotifyAsync(Guid.NewGuid(), "Svenska hits", ownerId: null, extras: null);
        await _notifier.NotifyAsync(Guid.NewGuid(), "Svenska hits", user.Id, new QuizGenerationExtras { PublishImmediately = true });
        await _notifier.NotifyAsync(Guid.NewGuid(), "Svenska hits", user.Id, new QuizGenerationExtras { AddToSeason = "julquiz" });

        await _email.DidNotReceiveWithAnyArgs().SendQuizReadyEmailAsync(default!, default!, default, default!, default!, default);
    }

    [Fact]
    public async Task ASeasonThemeAlone_StillSendsTheEmail()
    {
        var user = await AddUserAsync();

        await _notifier.NotifyAsync(Guid.NewGuid(), "Svenska hits", user.Id, new QuizGenerationExtras { Theme = "julquiz" });

        await EmailSent(user);
    }

    [Fact]
    public async Task EmailPreference_CanBeReadAndTurnedOff()
    {
        var user = await AddUserAsync();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns(user.Id);

        (await new GetEmailPreferencesQueryHandler(_context, currentUser).Handle(new GetEmailPreferencesQuery()))
            .Value.QuizReady.Should().BeTrue();

        (await new UpdateEmailPreferencesCommandHandler(_context, currentUser).Handle(new UpdateEmailPreferencesCommand { QuizReady = false }))
            .IsSuccess.Should().BeTrue();

        (await new GetEmailPreferencesQueryHandler(_context, currentUser).Handle(new GetEmailPreferencesQuery()))
            .Value.QuizReady.Should().BeFalse();
    }

    [Fact]
    public void Presence_ExpiresAfterTheWindow()
    {
        var userId = Guid.NewGuid();
        _presence.Touch(userId, Now);

        _presence.IsActive(userId, Now.AddSeconds(29), QuizReadyNotifier.PresenceWindow).Should().BeTrue();
        _presence.IsActive(userId, Now.AddSeconds(31), QuizReadyNotifier.PresenceWindow).Should().BeFalse();
        _presence.IsActive(Guid.NewGuid(), Now, QuizReadyNotifier.PresenceWindow).Should().BeFalse();
    }

    public void Dispose() => _context.Dispose();
}
