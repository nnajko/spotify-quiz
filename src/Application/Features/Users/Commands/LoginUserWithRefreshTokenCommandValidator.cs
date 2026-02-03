using FluentValidation;

namespace Application.Features.Users.Commands;

internal sealed class LoginUserWithRefreshTokenCommandValidator : AbstractValidator<LoginUserWithRefreshTokenCommand>
{
    public LoginUserWithRefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken)
            .NotEmpty().WithMessage("Refresh token is required.");
    }
}
