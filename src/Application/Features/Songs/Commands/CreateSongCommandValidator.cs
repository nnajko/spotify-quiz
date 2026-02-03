using FluentValidation;

namespace Application.Features.Songs.Commands;

internal sealed class CreateSongCommandValidator : AbstractValidator<CreateSongCommand>
{
    public CreateSongCommandValidator()
    {
        RuleFor(x => x.Identifier)
            .NotEmpty().WithMessage("Spotify track identifier is required.")
            .MaximumLength(36).WithMessage("Spotify track identifier must not exceed 36 characters.");
    }
}
