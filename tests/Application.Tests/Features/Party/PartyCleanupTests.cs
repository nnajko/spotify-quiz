using Application.Common.Interfaces;
using Application.Features.Party;
using Application.Features.Retention.Commands;
using Application.Features.Users.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Xunit;

namespace Application.Tests.Features.Party;

/// <summary>
/// Parties are throwaway private quizzes: deleted 30 days after creation by the daily retention
/// job, and together with the owner's account.
/// </summary>
public sealed class PartyCleanupTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 10, 16, 3, 30, 0, TimeSpan.Zero);

    private readonly MockDbContext _context = MockDbContext.Create();
    private int _songNumber;

    public void Dispose() => _context.Dispose();

    private User AddUser()
    {
        var user = new User
        {
            Email = $"{Guid.NewGuid():N}@example.com",
            PasswordHash = "hash",
            FirstName = "Test",
            LastName = "User",
            CreatedOnUtc = Now.AddDays(-100),
            EmailVerifiedOnUtc = Now.AddDays(-99)
        };
        _context.Users.Add(user);
        return user;
    }

    private List<Song> AddSongs(int count)
    {
        var songs = Enumerable.Range(0, count).Select(_ =>
        {
            var n = ++_songNumber;
            return new Song { Identifier = $"track{n}", Title = $"Låt {n}", Artist = $"Artist {n}", Year = 1990, PreviewUrl = $"https://p.scdn.co/{n}.mp3" };
        }).ToList();
        _context.Songs.AddRange(songs);
        return songs;
    }

    private Quiz AddParty(Guid ownerId, int ageDays)
    {
        var quiz = PartyQuiz.Create(ownerId, "Party – blandat", AddSongs(10), sourcePlaylistId: null, Now.AddDays(-ageDays));
        _context.Quizzes.Add(quiz);
        return quiz;
    }

    private Quiz AddNormalQuiz(Guid ownerId, int ageDays)
    {
        var quiz = new Quiz
        {
            Title = "Mitt quiz",
            Description = "Beskrivning",
            DecisiveQuestion = "Fråga",
            DecisiveAnswer = "Svar",
            OwnerId = ownerId,
            Created = Now.AddDays(-ageDays)
        };
        _context.Quizzes.Add(quiz);
        return quiz;
    }

    private static ApplyDataRetentionCommand RetentionCommand() => new()
    {
        Now = Now,
        UnverifiedAccountRetention = TimeSpan.FromDays(90),
        ReengagementProtection = TimeSpan.FromDays(90),
        ContactMessageRetention = TimeSpan.FromDays(365),
        TokenRetention = TimeSpan.FromDays(30),
        IpAddressRetention = TimeSpan.FromDays(30),
        ReportRetention = TimeSpan.FromDays(365),
        PartyRetention = TimeSpan.FromDays(30)
    };

    [Fact]
    public async Task Retention_deletes_parties_older_than_30_days_with_their_own_sections_and_questions()
    {
        var user = AddUser();
        var oldParty = AddParty(user.Id, ageDays: 31);
        var recentParty = AddParty(user.Id, ageDays: 5);
        var oldQuiz = AddNormalQuiz(user.Id, ageDays: 400);
        await _context.SaveChangesAsync().ConfigureAwait(true);
        var songCount = await _context.Songs.CountAsync().ConfigureAwait(true);
        var oldPartySections = oldParty.Sections.Select(s => s.Id).ToList();
        var oldPartyQuestions = oldParty.Sections.SelectMany(s => s.Questions).Select(q => q.Id).ToList();

        var handler = new ApplyDataRetentionCommandHandler(_context, NullLogger<ApplyDataRetentionCommandHandler>.Instance);
        var result = await handler.Handle(RetentionCommand()).ConfigureAwait(true);

        result.IsSuccess.Should().BeTrue();
        result.Value.PartiesDeleted.Should().Be(1);
        var remaining = await _context.Quizzes.Select(q => q.Id).ToListAsync().ConfigureAwait(true);
        remaining.Should().BeEquivalentTo([recentParty.Id, oldQuiz.Id]);
        (await _context.Sections.AnyAsync(s => oldPartySections.Contains(s.Id)).ConfigureAwait(true)).Should().BeFalse();
        (await _context.Questions.AnyAsync(q => oldPartyQuestions.Contains(q.Id)).ConfigureAwait(true)).Should().BeFalse();
        // Songs are shared with other quizzes and stay.
        (await _context.Songs.CountAsync().ConfigureAwait(true)).Should().Be(songCount);
    }

    [Fact]
    public async Task Retention_with_no_old_parties_deletes_nothing()
    {
        var user = AddUser();
        AddParty(user.Id, ageDays: 29);
        await _context.SaveChangesAsync().ConfigureAwait(true);

        var handler = new ApplyDataRetentionCommandHandler(_context, NullLogger<ApplyDataRetentionCommandHandler>.Instance);
        var result = await handler.Handle(RetentionCommand()).ConfigureAwait(true);

        result.Value.PartiesDeleted.Should().Be(0);
        (await _context.Quizzes.CountAsync().ConfigureAwait(true)).Should().Be(1);
    }

    [Fact]
    public async Task Deleting_an_account_deletes_its_parties_but_not_other_users_parties()
    {
        var user = AddUser();
        var other = AddUser();
        var party = AddParty(user.Id, ageDays: 1);
        var othersParty = AddParty(other.Id, ageDays: 1);
        await _context.SaveChangesAsync().ConfigureAwait(true);
        var partyQuestions = party.Sections.SelectMany(s => s.Questions).Select(q => q.Id).ToList();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns(user.Id);
        var handler = new DeleteUserCommandHandler(_context, currentUser, Substitute.For<ICacheInvalidationService>());

        var result = await handler.Handle(new DeleteUserCommand { Id = user.Id }).ConfigureAwait(true);

        result.IsSuccess.Should().BeTrue();
        (await _context.Quizzes.AnyAsync(q => q.Id == party.Id).ConfigureAwait(true)).Should().BeFalse();
        (await _context.Questions.AnyAsync(q => partyQuestions.Contains(q.Id)).ConfigureAwait(true)).Should().BeFalse();
        (await _context.Quizzes.AnyAsync(q => q.Id == othersParty.Id).ConfigureAwait(true)).Should().BeTrue();
    }
}
