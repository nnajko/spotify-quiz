using FluentValidation;

namespace Application.Features.Sections.Commands;

internal sealed class AddQuestionToSectionCommandValidator : AbstractValidator<AddQuestionToSectionCommand>
{
    public AddQuestionToSectionCommandValidator()
    {
        RuleFor(x => x.QuestionId)
            .NotEmpty().WithMessage("Question ID is required.");

        RuleFor(x => x.SectionId)
            .NotEmpty().WithMessage("Section ID is required.");
    }
}
