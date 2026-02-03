using FluentValidation;

namespace Application.Features.Songs.Commands;

internal sealed class DeleteSongCommandValidator : AbstractValidator<DeleteSongCommand>
{
    public DeleteSongCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Song ID is required.");
    }
}
