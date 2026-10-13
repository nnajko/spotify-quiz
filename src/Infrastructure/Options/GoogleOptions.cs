using FluentValidation;

namespace Infrastructure.Options;

public sealed class GoogleOptions
{
    public const string SectionName = "Google";

    /// <summary>
    /// OAuth 2.0 Web client ID from Google Cloud Console. Optional: when empty, Google sign-in
    /// is disabled and its endpoints report it as unavailable.
    /// </summary>
    public string? ClientId { get; init; }
}

internal sealed class GoogleOptionsValidation : AbstractValidator<GoogleOptions>
{
    public GoogleOptionsValidation()
    {
        RuleFor(x => x.ClientId)
            .Must(id => id!.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal))
            .When(x => !string.IsNullOrWhiteSpace(x.ClientId))
            .WithMessage("Google ClientId must be a Web client ID ending in .apps.googleusercontent.com");
    }
}
