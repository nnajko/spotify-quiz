namespace SharedKernel.Errors;

public static class RemoteControlErrors
{
    public static readonly ApplicationError SessionNotFound = new(
        "Remote.SessionNotFound",
        "The remote control session has ended.");

    public static readonly ApplicationError TokenNotFound = new(
        "Remote.TokenNotFound",
        "This pairing link is not valid.");

    public static readonly ApplicationError TokenExpired = new(
        "Remote.TokenExpired",
        "This pairing link has expired.");

    public static readonly ApplicationError TokenUsed = new(
        "Remote.TokenUsed",
        "This pairing link has already been used.");

    public static readonly ApplicationError NotPaired = new(
        "Remote.NotPaired",
        "This device is not paired as a remote control.");

    public static readonly ApplicationError NotScreen = new(
        "Remote.NotScreen",
        "This connection has no remote control session.");

    public static readonly ApplicationError InvalidCommand = new(
        "Remote.InvalidCommand",
        "Unknown remote control command.");

    public static readonly ApplicationError InvalidStatus = new(
        "Remote.InvalidStatus",
        "The screen status is invalid.");

    public static readonly ApplicationError RateLimited = new(
        "Remote.RateLimited",
        "Too many remote control sessions. Please wait a while and try again.");
}
