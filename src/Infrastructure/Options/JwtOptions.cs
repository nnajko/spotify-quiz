using System.Text;

using FluentValidation;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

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
        // HS256 needs a key of at least 256 bits; shorter keys fail at signing time anyway.
        RuleFor(x => x.Secret).Must(s => s is not null && System.Text.Encoding.UTF8.GetByteCount(s) >= 32)
            .WithMessage("Jwt:Secret must be at least 32 bytes.");
        RuleFor(x => x.Issuer).NotEmpty();
        RuleFor(x => x.Audience).NotEmpty();
        RuleFor(x => x.ExpirationInMinutes).GreaterThan(0).LessThanOrEqualTo(60);
    }
}

public sealed class ConfigureJwtBearerOptions(
    IOptions<JwtOptions> options
) : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(JwtBearerOptions bearerOptions)
    {
        bearerOptions.RequireHttpsMetadata = false;
        bearerOptions.MapInboundClaims = false;  // Don't remap JWT claims to .NET claim types
        bearerOptions.TokenValidationParameters = new TokenValidationParameters
        {
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.Secret)),
            ValidIssuer = options.Value.Issuer,
            ValidAudience = options.Value.Audience,
            // Only the algorithm we sign with; rejects tokens that claim anything else.
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.Zero
        };
    }

    public void Configure(string? name, JwtBearerOptions bearerOptions)
    {
        Configure(bearerOptions);
    }
}