using Application.Common.Interfaces;

using Infrastructure.Options;

using Microsoft.Extensions.Options;

namespace Infrastructure.Services;

internal sealed class MailingSettings(
    IOptions<MailingOptions> mailingOptions,
    IOptions<SmtpOptions> smtpOptions,
    IOptions<LegalOptions> legalOptions
) : IMailingSettings
{
    private const string FallbackContactEmail = "me@blomqvistniklas.se";

    public int PerMinute => mailingOptions.Value.PerMinute;
    public int DailyLimit => mailingOptions.Value.DailyLimit;
    public Uri FrontendBaseUrl => smtpOptions.Value.FrontendBaseUrl;
    public Uri? ApiBaseUrl =>
        Uri.TryCreate(mailingOptions.Value.ApiBaseUrl, UriKind.Absolute, out var uri) ? uri : null;
    public string BusinessName => legalOptions.Value.SellerName;

    public string ContactEmail =>
        !string.IsNullOrWhiteSpace(legalOptions.Value.SellerEmail) ? legalOptions.Value.SellerEmail
        : !string.IsNullOrWhiteSpace(smtpOptions.Value.ToEmail) ? smtpOptions.Value.ToEmail
        : FallbackContactEmail;
}
