using FluentValidation;

namespace Application.Features.Sections.Commands;

internal sealed class AddSpotifyTrackQuestionCommandValidator : AbstractValidator<AddSpotifyTrackQuestionCommand>
{
    public AddSpotifyTrackQuestionCommandValidator()
    {
        RuleFor(x => x.SectionId)
            .NotEmpty().WithMessage("Section ID is required.");

        RuleFor(x => x.SpotifyTrackId)
            .NotEmpty().WithMessage("Spotify track identifier must not be empty.")
            .MaximumLength(36).WithMessage("Spotify track identifier must not exceed 36 characters.");
    }
}
