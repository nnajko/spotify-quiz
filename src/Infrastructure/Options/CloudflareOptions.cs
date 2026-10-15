using FluentValidation;

namespace Infrastructure.Options;

/// <summary>
/// Cloudflare cache purging. Optional: without a zone id and API token, purging is turned off.
/// The token only needs the "Zone → Cache Purge → Purge" permission for the site's zone.
/// </summary>
public sealed class CloudflareOptions
{
    public const string SectionName = "Cloudflare";

    public const string DefaultSiteUrl = "https://www.quizlas.se";

    public string ZoneId { get; init; } = string.Empty;

    public string ApiToken { get; init; } = string.Empty;

    /// <summary>The public site whose pages are purged; purge requests use absolute URLs.</summary>
    public string SiteUrl { get; init; } = DefaultSiteUrl;

    public bool IsEnabled => !string.IsNullOrWhiteSpace(ZoneId) && !string.IsNullOrWhiteSpace(ApiToken);
}

internal sealed class CloudflareOptionsValidation : AbstractValidator<CloudflareOptions>
{
    public CloudflareOptionsValidation()
    {
        // Both or neither: a half-configured setup would silently never purge.
        RuleFor(x => x.ZoneId)
            .NotEmpty()
            .When(x => !string.IsNullOrWhiteSpace(x.ApiToken))
            .WithMessage("Cloudflare:ZoneId is required when Cloudflare:ApiToken is set.");

        RuleFor(x => x.ApiToken)
            .NotEmpty()
            .When(x => !string.IsNullOrWhiteSpace(x.ZoneId))
            .WithMessage("Cloudflare:ApiToken is required when Cloudflare:ZoneId is set.");

        RuleFor(x => x.ZoneId)
            .Matches("^[a-fA-F0-9]{32}$")
            .When(x => !string.IsNullOrWhiteSpace(x.ZoneId))
            .WithMessage("Cloudflare:ZoneId must be the 32-character zone id from the Cloudflare dashboard.");

        RuleFor(x => x.SiteUrl)
            .Must(BeAbsoluteHttpUrl)
            .WithMessage("Cloudflare:SiteUrl must be an absolute http(s) URL, e.g. https://www.quizlas.se.");
    }

    private static bool BeAbsoluteHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
