namespace Application.Common.DTOs;

public sealed record PlaylistPreviewDto
{
    public required int TrackCount { get; init; }
    public required IReadOnlyList<PlaylistPreviewTrackDto> Tracks { get; init; }
}

public sealed record PlaylistPreviewTrackDto
{
    public required string Identifier { get; init; }
    public required string Title { get; init; }
    public required string Artist { get; init; }
}
