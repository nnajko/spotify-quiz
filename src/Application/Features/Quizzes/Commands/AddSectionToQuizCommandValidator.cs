using FluentValidation;

namespace Application.Features.Quizzes.Commands;

internal sealed class AddSectionToQuizCommandValidator : AbstractValidator<AddSectionToQuizCommand>
{
    public AddSectionToQuizCommandValidator()
    {
        RuleFor(x => x.QuizId)
            .NotEmpty().WithMessage("Quiz ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title is required.")
            .MaximumLength(100).WithMessage("Title must not exceed 100 characters.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Description is required.")
            .MaximumLength(400).WithMessage("Description must not exceed 400 characters.");
    }
}
