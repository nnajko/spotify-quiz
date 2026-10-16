using Application.Features.TvDisplay;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.TvDisplay;

public sealed class TvScreenStoreTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 16, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Open_IssuesASixCharacterCodeFromTheJoinCodeAlphabet()
    {
        var store = new InMemoryTvScreenStore();

        var pairing = store.Open("tv-1", T0);

        pairing.Code.Should().HaveLength(InMemoryTvScreenStore.CodeLength);
        pairing.Code.All(InMemoryTvScreenStore.CodeAlphabet.Contains).Should().BeTrue();
        pairing.ExpiresAt.Should().Be(T0 + InMemoryTvScreenStore.CodeLifetime);
        store.Find(pairing.ScreenId)!.IsScreenKey(pairing.ScreenKey).Should().BeTrue();
    }

    [Fact]
    public void Pair_BindsTheTvToTheGame()
    {
        var store = new InMemoryTvScreenStore();
        var pairing = store.Open("tv-1", T0);

        // Codes are typed from across the room: spaces between the characters are fine
        var result = store.Pair($" {pairing.Code[..3]} {pairing.Code[3..]} ", "GAME23", T0.AddMinutes(1));

        result.IsSuccess.Should().BeTrue();
        result.Value.Screen.GameCode.Should().Be("GAME23");
        result.Value.Replaced.Should().BeNull();
        store.FindByGame("GAME23")!.Id.Should().Be(pairing.ScreenId);
    }

    [Fact]
    public void Pair_CodeIsSingleUse()
    {
        var store = new InMemoryTvScreenStore();
        var pairing = store.Open("tv-1", T0);
        store.Pair(pairing.Code, "GAME23", T0).IsSuccess.Should().BeTrue();

        var again = store.Pair(pairing.Code, "OTHER2", T0.AddSeconds(5));

        again.ApplicationError.Should().Be(TvErrors.CodeUsed);
        store.FindByGame("OTHER2").Should().BeNull();
    }

    [Fact]
    public void Pair_ExpiredCode_IsRejected()
    {
        var store = new InMemoryTvScreenStore();
        var pairing = store.Open("tv-1", T0);

        var result = store.Pair(pairing.Code, "GAME23", T0 + InMemoryTvScreenStore.CodeLifetime);

        result.ApplicationError.Should().Be(TvErrors.CodeExpired);
    }

    [Fact]
    public void IssueCode_InvalidatesThePreviousCode()
    {
        var store = new InMemoryTvScreenStore();
        var first = store.Open("tv-1", T0);
        var second = store.IssueCode(first.ScreenId, T0.AddMinutes(1)).Value;

        store.Pair(first.Code, "GAME23", T0.AddMinutes(2)).ApplicationError.Should().Be(TvErrors.CodeExpired);
        store.Pair(second.Code, "GAME23", T0.AddMinutes(2)).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABC")]
    [InlineData("ABCDE0")]
    [InlineData("ZZZZZZ")]
    public void Pair_UnknownOrMalformedCode_IsNotFound(string? code)
    {
        var store = new InMemoryTvScreenStore();
        store.Open("tv-1", T0);

        store.Pair(code, "GAME23", T0).ApplicationError.Should().Be(TvErrors.CodeNotFound);
    }

    [Fact]
    public void Pair_ASecondTvReplacesTheFirst()
    {
        var store = new InMemoryTvScreenStore();
        var first = store.Open("tv-1", T0);
        var second = store.Open("tv-2", T0);
        store.Pair(first.Code, "GAME23", T0);

        var result = store.Pair(second.Code, "GAME23", T0.AddMinutes(1)).Value;

        result.Replaced!.Id.Should().Be(first.ScreenId);
        store.Find(first.ScreenId)!.GameCode.Should().BeNull();
        store.FindByGame("GAME23")!.Id.Should().Be(second.ScreenId);
    }

    [Fact]
    public void Unpair_ReturnsTheTvToShowingACode()
    {
        var store = new InMemoryTvScreenStore();
        var pairing = store.Open("tv-1", T0);
        store.Pair(pairing.Code, "GAME23", T0);

        var screen = store.Unpair("GAME23", T0.AddMinutes(1));

        screen!.Id.Should().Be(pairing.ScreenId);
        screen.GameCode.Should().BeNull();
        store.FindByGame("GAME23").Should().BeNull();
        store.Unpair("GAME23", T0.AddMinutes(2)).Should().BeNull();
    }

    [Fact]
    public void Detach_OnlyForTheCurrentConnection()
    {
        var store = new InMemoryTvScreenStore();
        var screen = store.Find(store.Open("tv-1", T0).ScreenId)!;
        screen.Attach("tv-2", T0.AddMinutes(1));

        screen.Detach("tv-1", T0.AddMinutes(2)).Should().BeFalse();
        screen.Detach("tv-2", T0.AddMinutes(2)).Should().BeTrue();
        screen.ConnectionId.Should().BeNull();
    }

    [Fact]
    public void RemoveIdle_DropsIdleScreensAndTheirGameBinding()
    {
        var store = new InMemoryTvScreenStore();
        var pairing = store.Open("tv-1", T0);
        store.Pair(pairing.Code, "GAME23", T0);

        var removed = store.RemoveIdle(T0.AddHours(1), T0.AddHours(5));

        removed.Should().ContainSingle(s => s.Id == pairing.ScreenId);
        store.Find(pairing.ScreenId).Should().BeNull();
        store.FindByGame("GAME23").Should().BeNull();
    }
}
