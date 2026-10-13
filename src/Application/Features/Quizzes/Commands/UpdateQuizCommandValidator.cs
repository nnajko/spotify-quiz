using FluentValidation;

namespace Application.Features.Quizzes.Commands;

internal sealed class UpdateQuizCommandValidator : AbstractValidator<UpdateQuizCommand>
{
    public UpdateQuizCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Quiz ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title is required.")
            .MaximumLength(100).WithMessage("Title must not exceed 100 characters.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Description is required.")
            .MaximumLength(400).WithMessage("Description must not exceed 400 characters.");

        RuleFor(x => x.DecisiveQuestion)
            .NotEmpty().WithMessage("Decisive question is required.")
            .MaximumLength(200).WithMessage("Decisive question must not exceed 200 characters.");

        RuleFor(x => x.DecisiveAnswer)
            .NotEmpty().WithMessage("Decisive answer is required.")
            .MaximumLength(100).WithMessage("Decisive answer must not exceed 100 characters.");
    }
}