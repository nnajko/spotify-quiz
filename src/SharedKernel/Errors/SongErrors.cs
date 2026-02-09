namespace SharedKernel.Errors;

public static class SongErrors
{
    public static readonly ApplicationError NotFound = new("Song.NotFound", "Song with the given id does not exist.");
    public static readonly ApplicationError AlreadyExists = new("Song.AlreadyExists", "A song with this identifier already exists.");
    public static readonly ApplicationError InvalidIdentifier = new("Song.InvalidIdentifier", "The provided Spotify track identifier is invalid.");
    public static readonly ApplicationError CouldNotGetInformation = new("Song.NoInformation", "Could not get information about song.");
}