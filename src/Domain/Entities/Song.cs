using Domain.Common;

namespace Domain.Entities;

public class Song : BaseAuditableEntity
{
    public required string Identifier { get; init; }
    public required string Artist { get; init; }
    public required string Title { get; init; }
    public string Album { get; set; } = string.Empty;
    public int Year { get; set; }
    /// <summary>The song has been through the original-release lookup (whatever the outcome).</summary>
    public bool IsOriginalReleaseVerified { get; set; }

    /// <summary>
    /// The year is trusted as the original release: the AI was highly confident and its year isn't
    /// later than Spotify's. Only these songs get a "Gissa året" step.
    /// </summary>
    public bool IsYearReliable { get; set; }

    /// <summary>When the year was last checked with the current rules; null means it needs a (re)check.</summary>
    public DateTime? YearCheckedOnUtc { get; set; }
    public string? Isrc { get; set; }
    public string? PreviewUrl { get; set; }
}