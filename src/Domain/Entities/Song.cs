using Domain.Common;

namespace Domain.Entities;

public class Song : BaseAuditableEntity
{
    public required string Identifier { get; init; }
    public required string Artist { get; init; }
    public required string Title { get; init; }
    public string Album { get; set; } = string.Empty;
    public int Year { get; set; }
    public bool IsOriginalReleaseVerified { get; set; }
    public string? Isrc { get; set; }
    public string? PreviewUrl { get; set; }
}