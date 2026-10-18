namespace SharedKernel.Errors;

public static class PlaybackFailureErrors
{
    public static readonly ApplicationError InvalidDays = new("PlaybackFailures.InvalidDays", "days must be 7 or 30.");
    public static readonly ApplicationError InvalidReport = new("PlaybackFailures.InvalidReport", "The playback failure report is invalid.");
    public static readonly ApplicationError LookupFailed = new("PlaybackFailures.LookupFailed", "Could not look up a new preview right now.");
}
