using FluentValidation;

namespace Application.Features.Questions.Commands;

internal sealed class DeleteQuestionCommandValidator : AbstractValidator<DeleteQuestionCommand>
{
    public DeleteQuestionCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Question ID is required.");
    }
}
