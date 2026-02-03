namespace Api.Contracts.Sections;

internal sealed class UpdateSectionRequest
{
    public required string Title { get; init; }
    public required string Description { get; init; }
}
