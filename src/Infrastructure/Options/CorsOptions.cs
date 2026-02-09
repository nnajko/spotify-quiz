using FluentValidation;

using Microsoft.Extensions.Options;

namespace Infrastructure.Options;

public class CorsOptions
{
    public const string SectionName = "Cors";
    public const string PolicyName = "AllowFrontend";

    public required IReadOnlyList<string> AllowedOrigins { get; init; }
}

internal sealed class CorsOptionsValidation : AbstractValidator<CorsOptions>
{
    public CorsOptionsValidation()
    {
        RuleFor(x => x.AllowedOrigins).NotEmpty();
        RuleForEach(x => x.AllowedOrigins).NotEmpty();
    }
}

public sealed class ConfigureCorsOptions(
    IOptions<CorsOptions> options
) : IConfigureNamedOptions<Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions>
{
    public void Configure(Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions corsOptions)
    {
        corsOptions.AddPolicy(CorsOptions.PolicyName, policy =>
        {
            policy.WithOrigins([.. options.Value.AllowedOrigins])
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
    }

    public void Configure(string? name, Microsoft.AspNetCore.Cors.Infrastructure.CorsOptions corsOptions)
    {
        Configure(corsOptions);
    }
}
