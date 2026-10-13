namespace SharedKernel.Errors;

public static class DailyChallengeErrors
{
    public static readonly ApplicationError NotEnoughSongs = new("Daily.NotEnoughSongs", "There are not enough songs with previews to create a daily challenge.");
    public static readonly ApplicationError PlayerKeyRequired = new("Daily.PlayerKeyRequired", "A player key is required when not logged in.");
    public static readonly ApplicationError InvalidPosition = new("Daily.InvalidPosition", "The song position is not part of today's challenge.");
    public static readonly ApplicationError AlreadyAnswered = new("Daily.AlreadyAnswered", "This song has already been answered.");
    public static readonly ApplicationError DateInPast = new("Daily.DateInPast", "Past daily challenges cannot be changed.");
    public static readonly ApplicationError AlreadyPlayed = new("Daily.AlreadyPlayed", "Players have already started this challenge, so its songs can no longer be changed.");
    public static readonly ApplicationError InvalidSongs = new("Daily.InvalidSongs", "Pick five different songs that all have a preview.");
    public static readonly ApplicationError NotFound = new("Daily.NotFound", "No daily challenge exists for that date.");
}
