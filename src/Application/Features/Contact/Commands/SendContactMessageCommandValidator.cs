using FluentValidation;

namespace Application.Features.Contact.Commands;

internal sealed class SendContactMessageCommandValidator : AbstractValidator<SendContactMessageCommand>
{
    private const int MaxMessageLength = 2000;

    public SendContactMessageCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .MaximumLength(254).WithMessage("Email must not exceed 254 characters.")
            .EmailAddress().WithMessage("Please provide a valid email address.");

        RuleFor(x => x.Message)
            .NotEmpty().WithMessage("Message is required.")
            .MaximumLength(MaxMessageLength).WithMessage($"Message must not exceed {MaxMessageLength} characters.");
    }
}
