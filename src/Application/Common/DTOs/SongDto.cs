namespace Application.Common.DTOs;

public sealed record SongDto
{
    public required Guid Id { get; init; }
    public required string Identifier { get; init; }
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required string Album { get; init; }
    public required int Year { get; init; }

    /// <summary>
    /// Whether <see cref="Year"/> is the song's checked original release year, so it can be used
    /// for the "Gissa året" step. False for songs that haven't been checked yet.
    /// </summary>
    public bool YearVerified { get; init; }
    public string? PreviewUrl { get; init; }

    /// <summary>International recording code; its country prefix (e.g. SE) helps balance party options.</summary>
    public string? Isrc { get; init; }
}