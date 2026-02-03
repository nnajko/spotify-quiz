using FluentValidation;

namespace Application.Features.Quizzes.Commands;

internal sealed class DeleteQuizCommandValidator : AbstractValidator<DeleteQuizCommand>
{
    public DeleteQuizCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Quiz ID is required.");
    }
}
