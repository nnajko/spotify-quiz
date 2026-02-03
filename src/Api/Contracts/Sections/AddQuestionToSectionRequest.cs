namespace Api.Contracts.Sections;

internal sealed class AddQuestionToSectionRequest
{
    public Guid SectionId { get; set; }
    public Guid QuestionId { get; set; }
}