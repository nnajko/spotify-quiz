using Domain.Common;

namespace Domain.Entities;

public class Song : BaseAuditableEntity
{
    public required string Identifier { get; init; }
    public required string Artist { get; init; }
    public required string Title { get; init; }
    public required string Album { get; init; }
    public required int Year { get; init; }
}