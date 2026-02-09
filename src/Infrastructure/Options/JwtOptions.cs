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
        RuleFor(x => x.Secret).MinimumLength(30);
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
            ClockSkew = TimeSpan.Zero
        };
    }

    public void Configure(string? name, JwtBearerOptions bearerOptions)
    {
        Configure(bearerOptions);
    }
}