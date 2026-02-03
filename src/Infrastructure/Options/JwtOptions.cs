using FluentValidation;

namespace Infrastructure.Options;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    
    public required string Secret { get; init; }
    public required string Issuer { get; init; }
    public required string Audience { get; init; }
    public required int ExpirationInMinutes { get; init; }
}

internal sealed class JwtOptionsValidation : AbstractValidator<JwtOptions>
{
    public JwtOptionsValidation()
    {
        RuleFor(x => x.Secret).MinimumLength(30);
        RuleFor(x => x.Issuer).NotEmpty();
        RuleFor(x => x.Audience).NotEmpty();
        RuleFor(x => x.ExpirationInMinutes).GreaterThan(0).LessThanOrEqualTo(60);
    }
}
