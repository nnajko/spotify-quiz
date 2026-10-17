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
    public static string PublicQuizzes(int page, int pageSize, string? searchTerm, string sort = "Latest", string? kind = null)
        => $"{PublicQuizzesPrefix}{sort}_{page}_{pageSize}_{searchTerm ?? "all"}_{kind ?? "any"}";

    /// <summary>Prefix of the top-rated public listings, which change when a rating changes.</summary>
    public const string PublicQuizzesTopRatedPrefix = PublicQuizzesPrefix + "TopRated_";

    /// <summary>Active site banner.</summary>
    public const string ActiveBanner = "active_banner";

    /// <summary>Prefix for season quiz lists.</summary>
    public const string SeasonQuizzesPrefix = "season_quizzes_";

    public static string SeasonQuizzes(string slug) => $"{SeasonQuizzesPrefix}{slug}";

    /// <summary>Prefix for public profile pages.</summary>
    public const string PublicProfilePrefix = "public_profile_";

    public static string PublicProfile(string username) => $"{PublicProfilePrefix}{username}";

    /// <summary>Prefix for daily challenges, keyed by date.</summary>
    public const string DailyChallengePrefix = "daily_challenge_";

    public static string DailyChallenge(DateOnly date) => $"{DailyChallengePrefix}{date:yyyy-MM-dd}";

    /// <summary>Admin dashboard stats, keyed by period length.</summary>
    public static string AdminStats(int days) => $"admin_stats_{days}";

    /// <summary>Ranked "Nästa quiz" suggestions after playing a quiz (the anonymous part).</summary>
    public static string NextQuizzes(Guid quizId, string? kind) => $"next_quizzes_{quizId}_{kind ?? "any"}";

    /// <summary>Public totals for the landing page (quizzes created, rounds played).</summary>
    public const string PublicStats = "public_stats";

    /// <summary>How many library songs each decade has for parties.</summary>
    public const string PartyDecades = "party_decades";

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