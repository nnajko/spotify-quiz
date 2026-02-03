namespace Api.Contracts.Songs;

internal sealed class UpdateSongRequest
{
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required string Album { get; init; }
    public required int Year { get; init; }
}
