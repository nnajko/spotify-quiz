using Application.Features.RemoteControl;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.RemoteControl;

public sealed class RemoteSessionStoreTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 13, 20, 0, 0, TimeSpan.Zero);

    private readonly InMemoryRemoteSessionStore _store = new();

    // ──────────────────────────────────────────────
    // Pairing tokens
    // ──────────────────────────────────────────────

    [Fact]
    public void Open_IssuesUrlSafeTokenValidForFiveMinutes()
    {
        var pairing = _store.Open("screen-1", T0);

        pairing.Token.Should().HaveLength(43).And.MatchRegex("^[A-Za-z0-9_-]+$");
        pairing.ExpiresAt.Should().Be(T0 + InMemoryRemoteSessionStore.TokenLifetime);
        pairing.ScreenKey.Should().NotBe(pairing.Token);
        _store.Find(pairing.SessionId)!.IsScreen("screen-1").Should().BeTrue();
    }

    [Fact]
    public void Pair_TokenIsSingleUse()
    {
        var pairing = _store.Open("screen-1", T0);

        var first = _store.Pair(pairing.Token, "phone-1", T0.AddMinutes(1));
        var second = _store.Pair(pairing.Token, "phone-2", T0.AddMinutes(1));

        first.IsSuccess.Should().BeTrue();
        first.Value.Session.IsRemote("phone-1").Should().BeTrue();
        second.ApplicationError.Should().Be(RemoteControlErrors.TokenUsed);
        first.Value.Session.IsRemote("phone-2").Should().BeFalse();
    }

    [Fact]
    public void Pair_ExpiredToken_IsRejected()
    {
        var pairing = _store.Open("screen-1", T0);

        var result = _store.Pair(pairing.Token, "phone-1", T0 + InMemoryRemoteSessionStore.TokenLifetime);

        result.ApplicationError.Should().Be(RemoteControlErrors.TokenExpired);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Pair_UnknownOrMalformedToken_IsNotFound(string? token)
    {
        _store.Open("screen-1", T0);

        _store.Pair(token, "phone-1", T0).ApplicationError.Should().Be(RemoteControlErrors.TokenNotFound);
    }

    [Fact]
    public void IssueToken_InvalidatesThePreviousToken()
    {
        var first = _store.Open("screen-1", T0);
        var refreshed = _store.IssueToken(first.SessionId, T0.AddMinutes(1)).Value;

        _store.Pair(first.Token, "phone-1", T0.AddMinutes(2)).ApplicationError
            .Should().Be(RemoteControlErrors.TokenExpired);
        _store.Pair(refreshed.Token, "phone-1", T0.AddMinutes(2)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void IssueToken_UnknownSession_Fails()
    {
        _store.IssueToken(Guid.NewGuid(), T0).ApplicationError.Should().Be(RemoteControlErrors.SessionNotFound);
    }

    // ──────────────────────────────────────────────
    // Remotes
    // ──────────────────────────────────────────────

    [Fact]
    public void UnpairedConnection_IsNotARemote()
    {
        var session = _store.Find(_store.Open("screen-1", T0).SessionId)!;

        session.IsRemote("someone-else").Should().BeFalse();
        session.IsRemote("screen-1").Should().BeFalse();
    }

    [Fact]
    public void Remote_CanResumeWithItsKeyAfterDisconnecting()
    {
        var pairing = _store.Open("screen-1", T0);
        var paired = _store.Pair(pairing.Token, "phone-1", T0).Value;
        var session = paired.Session;

        session.DetachRemote("phone-1", T0).Should().BeTrue();
        session.ConnectedRemoteCount.Should().Be(0);
        session.IsRemote("phone-1").Should().BeFalse();

        session.ResumeRemote("wrong-key", "phone-1b", T0).Should().BeFalse();
        session.ResumeRemote(paired.RemoteKey, "phone-1b", T0).Should().BeTrue();
        session.IsRemote("phone-1b").Should().BeTrue();
        session.ConnectedRemoteCount.Should().Be(1);
    }

    [Fact]
    public void RevokeRemotes_UnpairsEveryRemoteAndInvalidatesTheirKeys()
    {
        var session = _store.Find(_store.Open("screen-1", T0).SessionId)!;
        var phone1 = _store.Pair(_store.IssueToken(session.Id, T0).Value.Token, "phone-1", T0).Value;
        _store.Pair(_store.IssueToken(session.Id, T0).Value.Token, "phone-2", T0);

        var revoked = session.RevokeRemotes(T0);

        revoked.Should().BeEquivalentTo(["phone-1", "phone-2"]);
        session.IsRemote("phone-1").Should().BeFalse();
        session.ResumeRemote(phone1.RemoteKey, "phone-1", T0).Should().BeFalse();
    }

    [Fact]
    public void Screen_CanResumeOnlyWithItsKey()
    {
        var pairing = _store.Open("screen-1", T0);
        var session = _store.Find(pairing.SessionId)!;

        session.DetachScreen("screen-1", T0).Should().BeTrue();
        session.ScreenConnectionId.Should().BeNull();
        session.IsScreenKey("wrong").Should().BeFalse();
        session.IsScreenKey(null).Should().BeFalse();
        session.IsScreenKey(pairing.ScreenKey).Should().BeTrue();
    }

    // ──────────────────────────────────────────────
    // Commands and status
    // ──────────────────────────────────────────────

    [Theory]
    [InlineData("next", true)]
    [InlineData("previous", true)]
    [InlineData("reveal", true)]
    [InlineData("togglePlay", true)]
    [InlineData("scoreboard", true)]
    [InlineData("start", true)]
    [InlineData("volumeUp", true)]
    [InlineData("volumeDown", true)]
    [InlineData("Next", false)]
    [InlineData("kick", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Commands_AreAllowListed(string? command, bool allowed)
    {
        RemoteCommands.IsAllowed(command).Should().Be(allowed);
    }

    [Fact]
    public void SetStatus_AcceptsTextsUpToTheLimit()
    {
        var session = _store.Find(_store.Open("screen-1", T0).SessionId)!;
        var status = new RemoteStatus
        {
            QuizTitle = new string('a', RemoteStatus.MaxTextLength),
            Answer = new string('b', RemoteStatus.MaxTextLength),
            Mode = "single",
            QuestionNumber = 3,
            TotalQuestions = 20
        };

        session.SetStatus(status, T0).IsSuccess.Should().BeTrue();
        session.LastStatus.Should().Be(status);
    }

    [Fact]
    public void SetStatus_RejectsOversizedText()
    {
        var session = _store.Find(_store.Open("screen-1", T0).SessionId)!;

        var result = session.SetStatus(new RemoteStatus { SongTitle = new string('x', RemoteStatus.MaxTextLength + 1) }, T0);

        result.ApplicationError.Should().Be(RemoteControlErrors.InvalidStatus);
        session.LastStatus.Should().BeNull();
    }

    [Theory]
    [InlineData(0.0, true)]
    [InlineData(0.55, true)]
    [InlineData(1.0, true)]
    [InlineData(-0.1, false)]
    [InlineData(1.5, false)]
    [InlineData(double.NaN, false)]
    public void SetStatus_ValidatesVolume(double volume, bool valid)
    {
        var session = _store.Find(_store.Open("screen-1", T0).SessionId)!;

        session.SetStatus(new RemoteStatus { Volume = volume }, T0).IsSuccess.Should().Be(valid);
    }

    [Theory]
    [InlineData("tv", 1)]
    [InlineData("single", -1)]
    [InlineData("phone", RemoteStatus.MaxNumber + 1)]
    public void SetStatus_RejectsInvalidModeOrNumbers(string mode, int questionNumber)
    {
        var session = _store.Find(_store.Open("screen-1", T0).SessionId)!;

        session.SetStatus(new RemoteStatus { Mode = mode, QuestionNumber = questionNumber }, T0)
            .ApplicationError.Should().Be(RemoteControlErrors.InvalidStatus);
    }

    [Fact]
    public void SetStatus_AcceptsAwayEntries()
    {
        var session = _store.Find(_store.Open("screen-1", T0).SessionId)!;
        var status = new RemoteStatus
        {
            Mode = "phone",
            Away = [new RemoteAwayEntry { Nickname = "Anna", TotalSeconds = 65, QuestionSeconds = 12, IsAwayNow = true }]
        };

        session.SetStatus(status, T0).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("", 1, 0)]
    [InlineData("Anna", -1, 0)]
    [InlineData("Anna", 0, RemoteAwayEntry.MaxSeconds + 1)]
    public void SetStatus_RejectsInvalidAwayEntries(string nickname, int totalSeconds, int questionSeconds)
    {
        var session = _store.Find(_store.Open("screen-1", T0).SessionId)!;
        var status = new RemoteStatus
        {
            Away = [new RemoteAwayEntry { Nickname = nickname, TotalSeconds = totalSeconds, QuestionSeconds = questionSeconds }]
        };

        session.SetStatus(status, T0).ApplicationError.Should().Be(RemoteControlErrors.InvalidStatus);
    }

    [Fact]
    public void SetStatus_RejectsTooManyAwayEntries()
    {
        var session = _store.Find(_store.Open("screen-1", T0).SessionId)!;
        var away = Enumerable.Range(0, RemoteStatus.MaxAwayEntries + 1)
            .Select(i => new RemoteAwayEntry { Nickname = $"P{i}" })
            .ToList();

        session.SetStatus(new RemoteStatus { Away = away }, T0)
            .ApplicationError.Should().Be(RemoteControlErrors.InvalidStatus);
    }

    // ──────────────────────────────────────────────
    // Cleanup
    // ──────────────────────────────────────────────

    [Fact]
    public void RemoveIdle_RemovesOnlyIdleSessionsAndTheirTokens()
    {
        var idle = _store.Open("screen-idle", T0);
        var active = _store.Open("screen-active", T0);
        _store.Find(active.SessionId)!.Touch(T0.AddHours(4));

        var removed = _store.RemoveIdle(T0.AddHours(1), T0.AddHours(5));

        removed.Select(s => s.Id).Should().Equal(idle.SessionId);
        _store.Find(idle.SessionId).Should().BeNull();
        _store.Find(active.SessionId).Should().NotBeNull();
        _store.Pair(idle.Token, "phone-1", T0.AddHours(5)).ApplicationError
            .Should().Be(RemoteControlErrors.TokenNotFound);
    }

    [Fact]
    public void Remove_ForgetsTheSessionAndItsTokens()
    {
        var pairing = _store.Open("screen-1", T0);

        _store.Remove(pairing.SessionId);

        _store.Find(pairing.SessionId).Should().BeNull();
        _store.Pair(pairing.Token, "phone-1", T0).ApplicationError.Should().Be(RemoteControlErrors.TokenNotFound);
    }
}
