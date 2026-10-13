using FluentValidation;

namespace Infrastructure.Options;

/// <summary>
/// Pacing for the re-engagement email campaign. Sending from a fresh mail server in small,
/// spaced-out batches keeps it from looking like a spam burst.
/// </summary>
public sealed class ReengagementOptions
{
    public const string SectionName = "Reengagement";

    public int BatchSize { get; init; } = 50;

    public int BatchIntervalMinutes { get; init; } = 60;

    public int MaxAttempts { get; init; } = 3;

    public int TokenValidityDays { get; init; } = 7;
}

internal sealed class ReengagementOptionsValidation : AbstractValidator<ReengagementOptions>
{
    public ReengagementOptionsValidation()
    {
        RuleFor(x => x.BatchSize).InclusiveBetween(1, 1000);
        RuleFor(x => x.BatchIntervalMinutes).InclusiveBetween(1, 24 * 60);
        RuleFor(x => x.MaxAttempts).InclusiveBetween(1, 10);
        RuleFor(x => x.TokenValidityDays).InclusiveBetween(1, 30);
    }
}
