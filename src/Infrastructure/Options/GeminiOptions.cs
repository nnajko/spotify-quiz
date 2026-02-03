using FluentValidation;

namespace Infrastructure.Options;

public class GeminiOptions
{
    public const string SectionName = "Gemini";
    
    public required string ApiKey { get; init; }
    public required string ModelName { get; init; }
}

internal sealed class GeminiOptionsValidation : AbstractValidator<GeminiOptions>
{
    public GeminiOptionsValidation()
    {
        RuleFor(x => x.ApiKey).NotEmpty();
        RuleFor(x => x.ModelName).NotEmpty();
    }
}
