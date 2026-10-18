using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// How often a song's preview clip failed to play, aggregated per day, error type and where it
/// was played. Reported anonymously by browsers; holds no personal data.
/// </summary>
public class SongPlaybackFailure : BaseEntity
{
    public const int MaxErrorTypeLength = 24;
    public const int MaxSourceLength = 16;
    public const int MaxPreviewHostLength = 100;

    public Guid SongId { get; init; }
    public Song? Song { get; init; }

    /// <summary>The UTC day the failures happened.</summary>
    public DateOnly Day { get; init; }

    /// <summary>"network", "decode", "unsupported", "aborted" or "unknown".</summary>
    public required string ErrorType { get; init; }

    /// <summary>Where the clip was played: "host", "tv", "solo", "daily", "quick", "party" or "other".</summary>
    public required string Source { get; init; }

    /// <summary>The host the clip was loaded from (e.g. audio-ssl.itunes.apple.com), never the full URL.</summary>
    public string? PreviewHost { get; set; }

    public int Count { get; set; }

    public DateTimeOffset LastFailedAt { get; set; }
}
