namespace Application.Common.Models;

public sealed record SongInformation
{
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required int ReleaseDate { get; init; }
    public required string Album { get; init; }
    public required string Question { get; init; }
    public required string Answer { get; init; }
};