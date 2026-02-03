using FluentValidation;

namespace Infrastructure.Options;

public sealed class SpotifyOptions
{
    public const string SectionName = "Spotify";

    public required string ClientId { get; init; }
    public required string ClientSecret { get; init; }
}

internal sealed class SpotifyOptionsValidation : AbstractValidator<SpotifyOptions>
{
    public SpotifyOptionsValidation()
    {
        RuleFor(x => x.ClientId).NotEmpty();
        RuleFor(x => x.ClientSecret).NotEmpty();
    }
}
