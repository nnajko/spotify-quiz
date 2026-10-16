namespace SharedKernel.Errors;

public static class PartyErrors
{
    public static readonly ApplicationError NotEnoughSongs = new(
        "Party.NotEnoughSongs",
        "The playlist needs at least 8 songs that have a preview clip to start a party.");

    public static readonly ApplicationError NotEnoughLibrarySongs = new(
        "Party.NotEnoughLibrarySongs",
        "There aren't enough songs with a preview clip for that decade yet. Pick another decade.");

    public static readonly ApplicationError InvalidDecade = new(
        "Party.InvalidDecade",
        "Choose a decade such as 1980, or leave it empty for all songs.");

    public static readonly ApplicationError NotAParty = new(
        "Party.NotAParty",
        "Only parties can be played in party mode.");

    public static readonly ApplicationError RateLimited = new(
        "Party.RateLimited",
        "You have started many parties in a short time. Please wait a little and try again.");

    public static readonly ApplicationError CannotPublish = new(
        "Party.CannotPublish",
        "A party started from a playlist can't be published. Create a quiz from the playlist instead.");
}
