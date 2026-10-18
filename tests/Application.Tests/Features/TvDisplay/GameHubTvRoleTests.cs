using Api.Features.LiveGames;

using Application.Common.Interfaces;
using Application.Features.LiveGames;
using Application.Features.RemoteControl;
using Application.Features.TvDisplay;

using FluentAssertions;

using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Xunit;

namespace Application.Tests.Features.TvDisplay;

/// <summary>A connection that registered as a TV must never be able to control a game or act as a player.</summary>
public sealed class GameHubTvRoleTests
{
    private static GameHub CreateTvConnection()
    {
        var hub = new GameHub(
            Substitute.For<ILiveGameStore>(),
            Substitute.For<IRemoteSessionStore>(),
            new InMemoryTvScreenStore(),
            Substitute.For<IRateLimitService>(),
            NullLogger<GameHub>.Instance);

        var items = new Dictionary<object, object?>();
        var context = Substitute.For<HubCallerContext>();
        context.ConnectionId.Returns("tv-connection");
        context.Items.Returns(items);
        hub.Context = context;

        // What TvOpen leaves on the connection
        items["role"] = "tv";
        items["code"] = "GAME23";
        return hub;
    }

    public static TheoryData<string> HostAndPlayerCalls => new()
    {
        "Start", "Next", "Previous", "Reveal", "ShowScoreboard", "Finish", "HostPairTv", "HostUnpairTv", "HostSetTvVolume", "HostPause", "HostResume", "SubmitChoice"
    };

    [Theory]
    [MemberData(nameof(HostAndPlayerCalls))]
    public async Task TvConnection_CannotInvokeHostOrPlayerMethods(string method)
    {
        using var hub = CreateTvConnection();

        Func<Task> act = method switch
        {
            "Start" => hub.Start,
            "Next" => hub.Next,
            "Previous" => hub.Previous,
            "Reveal" => hub.Reveal,
            "ShowScoreboard" => hub.ShowScoreboard,
            "Finish" => hub.Finish,
            "HostPairTv" => () => hub.HostPairTv("ABCDEF"),
            "HostUnpairTv" => hub.HostUnpairTv,
            "HostSetTvVolume" => () => hub.HostSetTvVolume(0.5),
            "HostPause" => hub.HostPause,
            "HostResume" => hub.HostResume,
            _ => () => hub.SubmitChoice(0)
        };

        await act.Should().ThrowAsync<HubException>();
    }

    [Fact]
    public void TvConnection_CannotReadHostTvStatus()
    {
        using var hub = CreateTvConnection();

        var act = () => hub.HostGetTvStatus();

        act.Should().Throw<HubException>();
    }
}
