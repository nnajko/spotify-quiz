namespace Api.Contracts.Songs;

internal sealed class SongResponse
{
        public required Guid Id { get; init; }
        public required string Identifier { get; init; }
        public required string Title { get; init; }
        public required string Artist { get; init; }
        public required string Album { get; init; }
        public required int Year { get; init; }
        public required DateTimeOffset CreatedOnUtc { get; init; }
        public required string CreatedBy { get; init; }
        public DateTimeOffset? ModifiedOnUtc { get; init; }
        public string? ModifiedBy { get; init; }
    
}