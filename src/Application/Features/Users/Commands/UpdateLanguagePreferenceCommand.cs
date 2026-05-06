using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using FluentValidation;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record UpdateLanguagePreferenceCommand : ICommand
{
    public required Guid UserId { get; init; }
    public required string Language { get; init; }
}

internal sealed class UpdateLanguagePreferenceCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<UpdateLanguagePreferenceCommand>
{
    private static readonly HashSet<string> SupportedLanguages = ["en", "sv"];

    public async Task<Result> Handle(UpdateLanguagePreferenceCommand command, CancellationToken cancellationToken = default)
    {
        if (!SupportedLanguages.Contains(command.Language))
        {
            return Result.Failure(new ApplicationError("User.InvalidLanguage", "Unsupported language."));
        }

        var user = await context.Users
            .FirstOrDefaultAsync(x => x.Id == command.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        user.LanguagePreference = command.Language;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}

internal sealed class UpdateLanguagePreferenceCommandValidator : AbstractValidator<UpdateLanguagePreferenceCommand>
{
    public UpdateLanguagePreferenceCommandValidator()
    {
        RuleFor(x => x.Language)
            .NotEmpty().WithMessage("Language is required.")
            .MaximumLength(10).WithMessage("Language code must be at most 10 characters.");
    }
}