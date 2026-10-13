using Domain.Enums;

using FluentValidation;

namespace Infrastructure.Options;

/// <summary>
/// Automated quiz moderation. Starts in Shadow mode: reviews are recorded but never change a quiz.
/// </summary>
public class ModerationOptions
{
    public const string SectionName = "Moderation";

    /// <summary>Off, Shadow or Auto. Defaults to Shadow.</summary>
    public ModerationMode Mode { get; init; } = ModerationMode.Shadow;

    /// <summary>Minimum AI confidence (0–1) to approve or request changes automatically in Auto mode.</summary>
    public double AutoApproveMinConfidence { get; init; } = 0.85;

    /// <summary>Gemini model for reviews. Falls back to Gemini:ModelName.</summary>
    public string? ModelName { get; init; }

    /// <summary>Timeout for one AI review call.</summary>
    public int TimeoutSeconds { get; init; } = 60;
}

internal sealed class ModerationOptionsValidation : AbstractValidator<ModerationOptions>
{
    public ModerationOptionsValidation()
    {
        RuleFor(x => x.Mode).IsInEnum();
        RuleFor(x => x.AutoApproveMinConfidence).InclusiveBetween(0.5, 1.0);
        RuleFor(x => x.ModelName).MaximumLength(100).When(x => x.ModelName is not null);
        RuleFor(x => x.TimeoutSeconds).InclusiveBetween(10, 300);
    }
}
