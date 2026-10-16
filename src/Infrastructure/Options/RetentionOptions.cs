using FluentValidation;

namespace Infrastructure.Options;

/// <summary>
/// Retention periods for personal data, as stated in the privacy policy. Changing these means
/// the privacy policy must be updated too.
/// </summary>
public sealed class RetentionOptions
{
    public const string SectionName = "Retention";

    public int UnverifiedAccountDays { get; init; } = 90;

    public int ReengagementProtectionDays { get; init; } = 90;

    public int ContactMessageDays { get; init; } = 365;

    public int TokenDays { get; init; } = 30;

    public int IpAddressDays { get; init; } = 30;

    public int ReportDays { get; init; } = 365;

    /// <summary>Party games (private party-only quizzes) are deleted this long after creation.</summary>
    public int PartyDays { get; init; } = 30;
}

internal sealed class RetentionOptionsValidation : AbstractValidator<RetentionOptions>
{
    public RetentionOptionsValidation()
    {
        RuleFor(x => x.UnverifiedAccountDays).InclusiveBetween(7, 3650);
        RuleFor(x => x.ReengagementProtectionDays).InclusiveBetween(7, 3650);
        RuleFor(x => x.ContactMessageDays).InclusiveBetween(1, 3650);
        RuleFor(x => x.TokenDays).InclusiveBetween(1, 3650);
        RuleFor(x => x.IpAddressDays).InclusiveBetween(1, 3650);
        RuleFor(x => x.ReportDays).InclusiveBetween(1, 3650);
        RuleFor(x => x.PartyDays).InclusiveBetween(1, 3650);
    }
}
