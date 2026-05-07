using FluentValidation;

namespace Infrastructure.Options;

public class QuizOptions
{
    public const string SectionName = "Quiz";

    /// <summary>
    /// Maximum number of single-question regenerations a quiz owner can use
    /// per quiz before being rate-limited. Defaults to 5.
    /// </summary>
    public int RegenerationCap { get; init; } = 5;
}

internal sealed class QuizOptionsValidation : AbstractValidator<QuizOptions>
{
    public QuizOptionsValidation()
    {
        // Floor at 0 (which effectively disables regen) and ceiling at 100 to
        // catch typos like "1000" without being arbitrarily restrictive.
        RuleFor(x => x.RegenerationCap).InclusiveBetween(0, 100);
    }
}
