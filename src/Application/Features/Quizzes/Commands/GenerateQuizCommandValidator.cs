using FluentValidation;

namespace Application.Features.Quizzes.Commands;

internal sealed class GenerateQuizCommandValidator : AbstractValidator<GenerateQuizCommand>
{
    public GenerateQuizCommandValidator()
    {
        RuleFor(x => x.SongIds)
            .NotNull().WithMessage("Song IDs are required.")
            .Must(x => x.Count >= 2).WithMessage("At least 2 songs are required to generate a quiz.");
    }
}
