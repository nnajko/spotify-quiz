namespace Application.Common.Models;

/// <summary>
/// Represents the original release information for a single song in a batch response from Gemini.
/// </summary>
public sealed record BatchSongInformationItem
{
    public required string Id { get; init; }
    public required string Album { get; init; }
    public required int ReleaseDate { get; init; }
    public required string Confidence { get; init; }
}
