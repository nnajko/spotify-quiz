namespace SharedKernel.Errors;

public static class PartyErrors
{
    public static readonly ApplicationError NotEnoughSongs = new(
        "Party.NotEnoughSongs",
        "The playlist needs at least 8 songs that have a preview clip to start a party.");

    public static readonly ApplicationError RateLimited = new(
        "Party.RateLimited",
        "You have started many parties in a short time. Please wait a little and try again.");

    public static readonly ApplicationError CannotPublish = new(
        "Party.CannotPublish",
        "A party started from a playlist can't be published. Create a quiz from the playlist instead.");
}
