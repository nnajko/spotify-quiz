namespace Application.Common.Constants;

/// <summary>
/// Centralized cache key definitions for the application.
/// Provides consistent cache key generation and prefix management.
/// </summary>
public static class CacheKeys
{
    /// <summary>
    /// Prefix for public quiz list caches.
    /// </summary>
    public const string PublicQuizzesPrefix = "public_quizzes_";

    /// <summary>
    /// Prefix for individual quiz caches.
    /// </summary>
    public const string QuizPrefix = "quiz_";

    /// <summary>
    /// Prefix for Spotify track caches.
    /// </summary>
    public const string SpotifyTrackPrefix = "spotify_track_";

    /// <summary>
    /// Generates a cache key for public quiz listings.
    /// </summary>
    /// <param name="page">The page number.</param>
    /// <param name="pageSize">The page size.</param>
    /// <param name="searchTerm">Optional search term.</param>
    /// <returns>The cache key.</returns>
    public static string PublicQuizzes(int page, int pageSize, string? searchTerm)
        => $"{PublicQuizzesPrefix}{page}_{pageSize}_{searchTerm ?? "all"}";

    /// <summary>
    /// Generates a cache key for an individual quiz.
    /// </summary>
    /// <param name="id">The quiz ID.</param>
    /// <returns>The cache key.</returns>
    public static string Quiz(Guid id) => $"{QuizPrefix}{id}";

    /// <summary>
    /// Generates a prefix for user-specific quiz caches.
    /// </summary>
    /// <param name="userId">The user ID.</param>
    /// <returns>The cache key prefix.</returns>
    public static string UserQuizzesPrefix(Guid userId) => $"user_quizzes_{userId}_";

    /// <summary>
    /// Generates a cache key for a Spotify track.
    /// </summary>
    /// <param name="trackId">The Spotify track ID.</param>
    /// <returns>The cache key.</returns>
    public static string SpotifyTrack(string trackId) => $"{SpotifyTrackPrefix}{trackId}";

    /// <summary>
    /// Prefix for Spotify playlist caches.
    /// </summary>
    public const string SpotifyPlaylistPrefix = "spotify_playlist_";

    /// <summary>
    /// Generates a cache key for a Spotify playlist's tracks.
    /// </summary>
    public static string SpotifyPlaylist(string playlistId) => $"{SpotifyPlaylistPrefix}{playlistId}";

    /// <summary>
    /// Prefix for iTunes preview-URL lookups.
    /// </summary>
    public const string ITunesPreviewPrefix = "itunes_preview_";

    /// <summary>
    /// Generates a cache key for an iTunes preview-URL lookup keyed by ISRC.
    /// </summary>
    public static string ITunesPreviewByIsrc(string isrc) => $"{ITunesPreviewPrefix}isrc_{isrc}";

    /// <summary>
    /// Generates a cache key for an iTunes preview-URL lookup keyed by artist+title.
    /// </summary>
    public static string ITunesPreviewByQuery(string artist, string title) => $"{ITunesPreviewPrefix}q_{artist}|{title}";

    /// <summary>
    /// Prefix for Deezer preview-URL lookups.
    /// </summary>
    public const string DeezerPreviewPrefix = "deezer_preview_";

    public static string DeezerPreviewByIsrc(string isrc) => $"{DeezerPreviewPrefix}isrc_{isrc}";
    public static string DeezerPreviewByQuery(string artist, string title) => $"{DeezerPreviewPrefix}q_{artist}|{title}";
}