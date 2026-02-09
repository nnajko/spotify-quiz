using FluentValidation;

namespace Infrastructure.Options;

public sealed class UnsplashOptions
{
    public const string SectionName = "Unsplash";

    public required string AccessKey { get; init; }
}

internal sealed class UnsplashOptionsValidation : AbstractValidator<UnsplashOptions>
{
    public UnsplashOptionsValidation()
    {
        RuleFor(x => x.AccessKey).NotEmpty();
    }
}
