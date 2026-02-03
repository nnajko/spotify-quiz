using FluentValidation;

namespace Application.Features.Songs.Commands;

internal sealed class UpdateSongCommandValidator : AbstractValidator<UpdateSongCommand>
{
    public UpdateSongCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Song ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title is required.")
            .MaximumLength(100).WithMessage("Title must not exceed 100 characters.");

        RuleFor(x => x.Artist)
            .NotEmpty().WithMessage("Artist is required.")
            .MaximumLength(100).WithMessage("Artist must not exceed 100 characters.");

        RuleFor(x => x.Album)
            .NotEmpty().WithMessage("Album is required.")
            .MaximumLength(100).WithMessage("Album must not exceed 100 characters.");

        RuleFor(x => x.Year)
            .GreaterThan(1900).WithMessage("Year must be after 1900.")
            .LessThanOrEqualTo(DateTime.UtcNow.Year + 1).WithMessage("Year cannot be in the future.");
    }
}
