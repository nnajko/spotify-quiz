using FluentValidation;

namespace Application.Features.Sections.Commands;

internal sealed class RemoveQuestionFromSectionCommandValidator : AbstractValidator<RemoveQuestionFromSectionCommand>
{
    public RemoveQuestionFromSectionCommandValidator()
    {
        RuleFor(x => x.SectionId)
            .NotEmpty().WithMessage("Section ID is required.");

        RuleFor(x => x.QuestionId)
            .NotEmpty().WithMessage("Question ID is required.");
    }
}
