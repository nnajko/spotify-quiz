namespace SharedKernel.Errors;

public static class SpotifyErrors
{
    public static readonly ApplicationError AuthFailed = new("Spotify.AuthFailed", "Failed to obtain access token from Spotify API.");
    public static readonly ApplicationError TrackNotFound = new("Spotify.TrackNotFound", "Failed to get track information from Spotify.");
    public static readonly ApplicationError InvalidResponse = new("Spotify.InvalidResponse", "Received an invalid response from Spotify API.");
    public static readonly ApplicationError PlaylistNotFound = new("Spotify.PlaylistNotFound", "Failed to fetch playlist from Spotify. The playlist may be private, removed, or the URL may be invalid.");
    public static readonly ApplicationError SpotifyOwnedPlaylist = new("Spotify.SpotifyOwnedPlaylist", "Spotify's own playlists (editorial lists and personal mixes like Discover Weekly) can't be read. Copy the songs into a playlist of your own and use that link.");
    public static readonly ApplicationError RateLimited = new("Spotify.RateLimited", "Spotify is busy right now. Please try again in a minute.");
    public static readonly ApplicationError Unavailable = new("Spotify.Unavailable", "Spotify could not be reached right now. Please try again in a moment.");
    public static readonly ApplicationError InvalidPlaylistUrl = new("Spotify.InvalidPlaylistUrl", "The provided value is not a valid Spotify playlist URL or ID.");
}