using FluentValidation;

namespace Infrastructure.Options;

public class GeminiOptions
{
    public const string SectionName = "Gemini";

    public required string ApiKey { get; init; }
    public required string ModelName { get; init; }
    public string? SongInfoModelName { get; init; }
    public int BatchSize { get; init; } = 10;
    public int TimeoutSeconds { get; init; } = 300;

    public string EffectiveSongInfoModelName => SongInfoModelName ?? ModelName;
}

internal sealed class GeminiOptionsValidation : AbstractValidator<GeminiOptions>
{
    public GeminiOptionsValidation()
    {
        RuleFor(x => x.ApiKey).NotEmpty();
        RuleFor(x => x.ModelName).NotEmpty();
        RuleFor(x => x.SongInfoModelName).MaximumLength(100).When(x => x.SongInfoModelName is not null);
        RuleFor(x => x.BatchSize).InclusiveBetween(1, 25);
        RuleFor(x => x.TimeoutSeconds).InclusiveBetween(60, 600);
    }
}
