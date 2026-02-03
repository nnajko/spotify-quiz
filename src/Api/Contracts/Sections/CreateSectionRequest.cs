namespace Api.Contracts.Sections;

internal sealed class CreateSectionRequest
{
    public required string Title { get; init; }
    public required string Description { get; init; }
}