using System.Globalization;

using Application.Common.DTOs;
using Application.Common.Interfaces;

using Infrastructure.Options;
using Infrastructure.Resources;

using MailKit.Net.Smtp;
using MailKit.Security;

using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MimeKit;

using SharedKernel;
using SharedKernel.Errors;

namespace Infrastructure.Services;

internal sealed partial class EmailService(
    IOptions<SmtpOptions> smtpOptions,
    IStringLocalizer<Emails> localizer,
    ILogger<EmailService> logger
) : IEmailService
{
    private readonly SmtpOptions _options = smtpOptions.Value;

    /// <summary>
    /// Gets a localized string using the specified language, temporarily switching the current UI culture.
    /// </summary>
    private string L(string key, string language, params object[] args)
    {
        var culture = new CultureInfo(language);
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = culture;
            var value = localizer[key];
            return args.Length > 0 ? string.Format(culture, value, args) : value;
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    public async Task<Result> SendContactEmailAsync(
        string senderEmail,
        string message,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        LogSendingEmail("contact", _options.ToEmail);

        var subject = $"Contact Form Submission from {senderEmail}";
        var body = BuildContactEmailBody(senderEmail, message, clientIp);

        return await SendEmailAsync(
            _options.ToEmail,
            subject,
            body,
            replyToEmail: senderEmail,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<Result> SendWelcomeEmailAsync(
        string email,
        string firstName,
        string language = "sv",
        CancellationToken cancellationToken = default)
    {
        LogSendingEmail("welcome", email);

        var subject = L("WelcomeSubject", language);
        var body = BuildWelcomeEmailBody(firstName, language);

        return await SendEmailAsync(email, subject, body, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Result> SendPasswordResetEmailAsync(
        string email,
        string resetToken,
        string language = "sv",
        CancellationToken cancellationToken = default)
    {
        LogSendingEmail("password-reset", email);

        var resetUrl = new Uri(_options.FrontendBaseUrl, $"/reset-password?token={Uri.EscapeDataString(resetToken)}");
        var subject = L("PasswordResetSubject", language);
        var body = BuildPasswordResetEmailBody(resetUrl.ToString(), language);

        return await SendEmailAsync(email, subject, body, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Result> SendPasswordResetConfirmationEmailAsync(
        string email,
        string language = "sv",
        CancellationToken cancellationToken = default)
    {
        LogSendingEmail("password-reset-confirmation", email);

        var subject = L("PasswordResetConfirmSubject", language);
        var body = BuildPasswordResetConfirmationEmailBody(language);

        return await SendEmailAsync(email, subject, body, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Result> SendEmailVerificationAsync(
        string email,
        string firstName,
        string verificationToken,
        string language = "sv",
        CancellationToken cancellationToken = default)
    {
        LogSendingEmail("email-verification", email);

        var verifyUrl = new Uri(_options.FrontendBaseUrl, $"/verify-email?token={Uri.EscapeDataString(verificationToken)}");
        var subject = L("VerifyEmailSubject", language);
        var body = BuildEmailVerificationBody(firstName, verifyUrl.ToString(), language);

        return await SendEmailAsync(email, subject, body, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Result> SendReengagementEmailAsync(
        string email,
        string firstName,
        string verificationToken,
        int validityDays,
        string language = "sv",
        CancellationToken cancellationToken = default)
    {
        LogSendingEmail("reengagement", email);

        var preview = RenderReengagementEmail(firstName, verificationToken, validityDays, language);

        return await SendEmailAsync(email, preview.Subject, preview.Html, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public EmailPreview RenderReengagementEmail(string firstName, string verificationToken, int validityDays, string language)
    {
        var verifyUrl = new Uri(_options.FrontendBaseUrl, $"/verify-email?token={Uri.EscapeDataString(verificationToken)}");
        var subject = L("ReengagementSubject", language);
        var body = BuildReengagementEmailBody(firstName, verifyUrl.ToString(), validityDays, language);
        return new EmailPreview(subject, body);
    }

    public async Task<Result> SendOrderConfirmationEmailAsync(
        OrderConfirmationEmailDto order,
        string language = "sv",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(order);

        LogSendingEmail("order-confirmation", order.Email);

        var subject = L("OrderSubject", language, order.OrderReference);
        var body = BuildOrderConfirmationBody(order, language);

        return await SendEmailAsync(order.Email, subject, body, replyToEmail: order.SellerEmail, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Result> SendAdminNewUserNotificationAsync(
        string email,
        string firstName,
        string lastName,
        CancellationToken cancellationToken = default)
    {
        LogSendingEmail("admin-new-user", _options.ToEmail);

        var subject = $"New user signup: {firstName} {lastName}";
        var body = $"""
            <html>
              <body style="font-family: sans-serif; line-height: 1.5;">
                <h2>New verified user on Quizlas</h2>
                <p><strong>Name:</strong> {System.Net.WebUtility.HtmlEncode(firstName)} {System.Net.WebUtility.HtmlEncode(lastName)}</p>
                <p><strong>Email:</strong> {System.Net.WebUtility.HtmlEncode(email)}</p>
                <p style="color: #666; font-size: 12px;">Sent automatically when a user verifies their email address.</p>
              </body>
            </html>
            """;

        return await SendEmailAsync(_options.ToEmail, subject, body, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public EmailPreview RenderMailingEmail(MailingEmailContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var html = BuildEmailLayout(
            System.Net.WebUtility.HtmlEncode(content.Heading),
            AccentGreen,
            content.BodyHtml,
            content.FooterHtml,
            content.Preheader);
        return new EmailPreview(content.Subject, html);
    }

    public async Task<Result> SendMailingEmailAsync(
        string email,
        EmailPreview mailing,
        MailingUnsubscribe unsubscribe,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mailing);
        ArgumentNullException.ThrowIfNull(unsubscribe);

        LogSendingEmail("mailing", email);

        return await SendEmailAsync(email, mailing.Subject, mailing.Html, unsubscribe: unsubscribe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Builds the MIME message. Mailings get List-Unsubscribe (and, with an https target,
    /// List-Unsubscribe-Post for one-click) so inboxes can offer their own unsubscribe button.
    /// </summary>
    internal MimeMessage BuildMessage(
        string toEmail,
        string subject,
        string htmlBody,
        string? replyToEmail = null,
        MailingUnsubscribe? unsubscribe = null)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_options.FromName, _options.FromEmail));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new TextPart(MimeKit.Text.TextFormat.Html) { Text = htmlBody };

        if (!string.IsNullOrEmpty(replyToEmail))
        {
            message.ReplyTo.Add(MailboxAddress.Parse(replyToEmail));
        }

        if (unsubscribe is not null)
        {
            var targets = new List<string>();
            if (unsubscribe.OneClickUrl is not null)
            {
                targets.Add($"<{unsubscribe.OneClickUrl.AbsoluteUri}>");
            }

            if (!string.IsNullOrWhiteSpace(unsubscribe.Mailto))
            {
                targets.Add($"<mailto:{unsubscribe.Mailto}?subject=Avregistrera>");
            }

            if (targets.Count > 0)
            {
                message.Headers.Add("List-Unsubscribe", string.Join(", ", targets));
            }

            if (unsubscribe.OneClickUrl is not null)
            {
                message.Headers.Add("List-Unsubscribe-Post", "List-Unsubscribe=One-Click");
            }
        }

        return message;
    }

    private async Task<Result> SendEmailAsync(
        string toEmail,
        string subject,
        string htmlBody,
        string? replyToEmail = null,
        MailingUnsubscribe? unsubscribe = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var message = BuildMessage(toEmail, subject, htmlBody, replyToEmail, unsubscribe);

            // Auto: implicit TLS on port 465, STARTTLS when offered on other ports (e.g. 25)
            var socketOptions = _options.UseSsl ? SecureSocketOptions.Auto : SecureSocketOptions.None;

            using var client = new SmtpClient();
            await client.ConnectAsync(_options.Host, _options.Port, socketOptions, cancellationToken)
                .ConfigureAwait(false);

            if (!string.IsNullOrEmpty(_options.Username))
            {
                await client.AuthenticateAsync(_options.Username, _options.Password ?? string.Empty, cancellationToken)
                    .ConfigureAwait(false);
            }

            await client.SendAsync(message, cancellationToken).ConfigureAwait(false);
            await client.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);

            LogEmailSent(toEmail);
            return Result.Success();
        }
#pragma warning disable CA1031 // Catch general exception to handle all email failures gracefully
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogEmailFailed(toEmail, ex.GetType().Name, ex.Message);
            return Result.Failure(ContactErrors.EmailSendFailed);
        }
    }

    // ──────────────────────────────────────────────
    // Email body builders
    // ──────────────────────────────────────────────

    // Brand colors
    private const string ColorHeaderBg = "#1a1a2e";
    private const string ColorPageBg = "#f0f2f5";
    private const string ColorContentBg = "#ffffff";
    private const string ColorText = "#374151";
    private const string ColorTextMuted = "#6b7280";
    private const string ColorTextFaint = "#9ca3af";
    private const string ColorFooterBg = "#f8f9fa";
    private const string ColorBorder = "#e5e7eb";

    // Per-email accent colors
    private const string AccentBlue = "#3b82f6";
    private const string AccentGreen = "#10b981";
    private const string AccentAmber = "#f59e0b";

    // Full logo with white text for the dark header, rendered at 2x (frontend static/logo-email.png)
    private const string LogoUrl = "https://www.quizlas.se/logo-email.png";

    /// <summary>
    /// Shared email layout wrapper for all user-facing emails.
    /// </summary>
    private static string BuildEmailLayout(string heading, string accentColor, string innerContent, string footerText, string? preheader = null)
    {
        // Preview text for inboxes: hidden in the body, padded so the inbox doesn't pull in more text
        var preheaderHtml = string.IsNullOrWhiteSpace(preheader)
            ? string.Empty
            : $"""<div style="display: none; max-height: 0; overflow: hidden; mso-hide: all;">{System.Net.WebUtility.HtmlEncode(preheader)}{string.Concat(Enumerable.Repeat("&#847;&zwnj;&nbsp;", 40))}</div>""";

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                <title>{{heading}}</title>
            </head>
            <body style="margin: 0; padding: 0; background-color: {{ColorPageBg}}; font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; -webkit-font-smoothing: antialiased;">
                {{preheaderHtml}}
                <!-- Outer wrapper for background color -->
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background-color: {{ColorPageBg}};">
                    <tr>
                        <td align="center" style="padding: 40px 20px;">
                            <!-- Main card container -->
                            <table role="presentation" width="600" cellpadding="0" cellspacing="0" style="max-width: 600px; width: 100%; border-radius: 12px; overflow: hidden; box-shadow: 0 4px 6px rgba(0, 0, 0, 0.07), 0 1px 3px rgba(0, 0, 0, 0.05);">
                                <!-- Header -->
                                <tr>
                                    <td style="background-color: {{ColorHeaderBg}}; padding: 36px 40px 28px; text-align: center;">
                                        <img src="{{LogoUrl}}" alt="Quizlas" width="180" height="57" style="display: block; margin: 0 auto 20px; max-width: 180px; height: auto;" />
                                        <h1 style="margin: 0; font-size: 24px; font-weight: 700; color: #ffffff; letter-spacing: -0.3px; line-height: 1.3;">{{heading}}</h1>
                                    </td>
                                </tr>
                                <!-- Accent bar -->
                                <tr>
                                    <td style="background-color: {{accentColor}}; height: 4px; font-size: 0; line-height: 0;">&nbsp;</td>
                                </tr>
                                <!-- Content -->
                                <tr>
                                    <td style="background-color: {{ColorContentBg}}; padding: 36px 40px;">
                                        {{innerContent}}
                                    </td>
                                </tr>
                                <!-- Footer -->
                                <tr>
                                    <td style="background-color: {{ColorFooterBg}}; border-top: 1px solid {{ColorBorder}}; padding: 24px 40px; text-align: center;">
                                        <p style="margin: 0 0 8px; font-size: 13px; color: {{ColorTextFaint}}; line-height: 1.5;">{{footerText}}</p>
                                        <a href="https://www.quizlas.se" style="font-size: 12px; color: {{ColorTextFaint}}; text-decoration: none;">quizlas.se</a>
                                    </td>
                                </tr>
                            </table>
                        </td>
                    </tr>
                </table>
            </body>
            </html>
            """;
    }

    /// <summary>
    /// Builds a styled CTA button for emails.
    /// </summary>
    private static string BuildButton(string text, string url, string accentColor)
    {
        return $$"""
            <table role="presentation" cellpadding="0" cellspacing="0" style="margin: 28px auto; text-align: center;">
                <tr>
                    <td style="border-radius: 8px; background-color: {{accentColor}};">
                        <a href="{{url}}" target="_blank" style="display: inline-block; padding: 14px 36px; font-size: 16px; font-weight: 600; color: #ffffff; text-decoration: none; border-radius: 8px; background-color: {{accentColor}};">{{text}}</a>
                    </td>
                </tr>
            </table>
            """;
    }

    private static string BuildContactEmailBody(string senderEmail, string message, string? clientIp)
    {
        var sanitizedMessage = System.Web.HttpUtility.HtmlEncode(message).Replace("\n", "<br>", StringComparison.Ordinal);
        var timestamp = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var ipAddress = System.Web.HttpUtility.HtmlEncode(clientIp ?? "Unknown");
        // The sender email is user input: a quoted local part can contain HTML and still parse
        var encodedEmail = System.Web.HttpUtility.HtmlEncode(senderEmail);
        var mailtoHref = System.Web.HttpUtility.HtmlAttributeEncode(
            "mailto:" + Uri.EscapeDataString(senderEmail).Replace("%40", "@", StringComparison.Ordinal));

        return $$"""
            <!DOCTYPE html>
            <html>
            <head>
                <style>
                    body { font-family: Arial, sans-serif; line-height: 1.6; color: #333; }
                    .container { max-width: 600px; margin: 0 auto; padding: 20px; }
                    .header { background-color: {{ColorHeaderBg}}; color: white; padding: 20px; border-radius: 8px 8px 0 0; }
                    .content { background-color: #f9f9f9; padding: 20px; border-radius: 0 0 8px 8px; }
                    .field { margin-bottom: 15px; }
                    .label { font-weight: bold; color: #666; }
                    .message { background-color: white; padding: 15px; border-radius: 4px; border: 1px solid #ddd; }
                    .footer { margin-top: 20px; font-size: 12px; color: #999; }
                </style>
            </head>
            <body>
                <div class="container">
                    <div class="header">
                        <h2>New Contact Form Submission</h2>
                    </div>
                    <div class="content">
                        <div class="field">
                            <span class="label">From:</span><br>
                            <a href="{{mailtoHref}}">{{encodedEmail}}</a>
                        </div>
                        <div class="field">
                            <span class="label">Message:</span>
                            <div class="message">{{sanitizedMessage}}</div>
                        </div>
                        <div class="footer">
                            Submitted at: {{timestamp}} UTC<br>
                            IP Address: {{ipAddress}}
                        </div>
                    </div>
                </div>
            </body>
            </html>
            """;
    }

    private string BuildWelcomeEmailBody(string firstName, string language)
    {
        var sanitizedName = System.Web.HttpUtility.HtmlEncode(firstName);
        var greeting = L("WelcomeGreeting", language, sanitizedName);
        var body = L("WelcomeBody", language);
        var credit = L("WelcomeCredit", language);
        var closing = L("WelcomeClosing", language);
        var heading = L("WelcomeHeading", language);
        var footer = L("Footer", language);

        var content = $$"""
            <p style="margin: 0 0 16px; font-size: 16px; color: {{ColorText}}; line-height: 1.6;">{{greeting}}</p>
            <p style="margin: 0 0 16px; font-size: 15px; color: {{ColorText}}; line-height: 1.6;">{{body}}</p>
            <div style="margin: 24px 0; padding: 16px 20px; background-color: #ecfdf5; border-left: 4px solid {{AccentGreen}}; border-radius: 0 8px 8px 0;">
                <p style="margin: 0; font-size: 15px; color: #065f46; line-height: 1.5;">{{credit}}</p>
            </div>
            <p style="margin: 0; font-size: 15px; color: {{ColorText}}; line-height: 1.6;">{{closing}}</p>
            """;

        return BuildEmailLayout(heading, AccentGreen, content, footer);
    }

    private string BuildPasswordResetEmailBody(string resetUrl, string language)
    {
        var sanitizedUrl = System.Web.HttpUtility.HtmlEncode(resetUrl);
        var heading = L("PasswordResetHeading", language);
        var body = L("PasswordResetBody", language);
        var action = L("PasswordResetAction", language);
        var buttonText = L("PasswordResetButton", language);
        var fallback = L("PasswordResetFallback", language);
        var ignore = L("PasswordResetIgnore", language);
        var footer = L("Footer", language);

        var button = BuildButton(buttonText, sanitizedUrl, AccentAmber);

        var content = $$"""
            <p style="margin: 0 0 16px; font-size: 15px; color: {{ColorText}}; line-height: 1.6;">{{body}}</p>
            <p style="margin: 0 0 8px; font-size: 15px; color: {{ColorText}}; line-height: 1.6;">{{action}}</p>
            {{button}}
            <p style="margin: 0 0 6px; font-size: 13px; color: {{ColorTextMuted}}; line-height: 1.5;">{{fallback}}</p>
            <p style="margin: 0 0 20px; font-size: 13px; color: {{AccentBlue}}; word-break: break-all; line-height: 1.5;"><a href="{{sanitizedUrl}}" style="color: {{AccentBlue}}; text-decoration: underline;">{{sanitizedUrl}}</a></p>
            <div style="margin-top: 24px; padding-top: 20px; border-top: 1px solid {{ColorBorder}};">
                <p style="margin: 0; font-size: 13px; color: {{ColorTextFaint}}; line-height: 1.5;">{{ignore}}</p>
            </div>
            """;

        return BuildEmailLayout(heading, AccentAmber, content, footer);
    }

    private string BuildPasswordResetConfirmationEmailBody(string language)
    {
        var heading = L("PasswordResetConfirmHeading", language);
        var body = L("PasswordResetConfirmBody", language);
        var login = L("PasswordResetConfirmLogin", language);
        var warning = L("PasswordResetConfirmWarning", language);
        var footer = L("Footer", language);

        var content = $$"""
            <div style="text-align: center; margin-bottom: 24px;">
                <div style="display: inline-block; width: 56px; height: 56px; border-radius: 50%; background-color: #ecfdf5; line-height: 56px; text-align: center;">
                    <span style="font-size: 28px; line-height: 56px;">&#10003;</span>
                </div>
            </div>
            <p style="margin: 0 0 16px; font-size: 15px; color: {{ColorText}}; line-height: 1.6; text-align: center;">{{body}}</p>
            <p style="margin: 0 0 24px; font-size: 15px; color: {{ColorText}}; line-height: 1.6; text-align: center;">{{login}}</p>
            <div style="margin-top: 24px; padding-top: 20px; border-top: 1px solid {{ColorBorder}};">
                <p style="margin: 0; font-size: 13px; color: {{ColorTextFaint}}; line-height: 1.5;">{{warning}}</p>
            </div>
            """;

        return BuildEmailLayout(heading, AccentGreen, content, footer);
    }

    public async Task<Result> SendQuizReadyEmailAsync(
        string email,
        string firstName,
        Guid quizId,
        string quizTitle,
        string language = "sv",
        CancellationToken cancellationToken = default)
    {
        LogSendingEmail("quiz-ready", email);

        var preview = RenderQuizReadyEmail(firstName, quizId, quizTitle, language);

        return await SendEmailAsync(email, preview.Subject, preview.Html, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public EmailPreview RenderQuizReadyEmail(string firstName, Guid quizId, string quizTitle, string language)
    {
        var readyUrl = new Uri(_options.FrontendBaseUrl, $"/quizzes/{quizId}/ready");
        var settingsUrl = new Uri(_options.FrontendBaseUrl, "/settings");
        var sanitizedName = System.Web.HttpUtility.HtmlEncode(firstName);
        var sanitizedTitle = System.Web.HttpUtility.HtmlEncode(quizTitle);
        var sanitizedUrl = System.Web.HttpUtility.HtmlEncode(readyUrl.ToString());
        var sanitizedSettingsUrl = System.Web.HttpUtility.HtmlEncode(settingsUrl.ToString());

        var subject = L("QuizReadySubject", language, quizTitle);
        var heading = L("QuizReadyHeading", language);
        var greeting = L("QuizReadyGreeting", language, sanitizedName);
        var body = L("QuizReadyBody", language, sanitizedTitle);
        var buttonText = L("QuizReadyButton", language);
        var unsubscribe = L("QuizReadyUnsubscribe", language,
            $"<a href=\"{sanitizedSettingsUrl}\" style=\"color: {ColorTextFaint}; text-decoration: underline;\">{L("QuizReadySettings", language)}</a>");
        var footer = L("Footer", language);

        var button = BuildButton(buttonText, sanitizedUrl, AccentGreen);

        var content = $$"""
            <p style="margin: 0 0 16px; font-size: 16px; color: {{ColorText}}; line-height: 1.6;">{{greeting}}</p>
            <p style="margin: 0 0 8px; font-size: 15px; color: {{ColorText}}; line-height: 1.6;">{{body}}</p>
            {{button}}
            <div style="margin-top: 24px; padding-top: 20px; border-top: 1px solid {{ColorBorder}};">
                <p style="margin: 0; font-size: 13px; color: {{ColorTextFaint}}; line-height: 1.5;">{{unsubscribe}}</p>
            </div>
            """;

        return new EmailPreview(subject, BuildEmailLayout(heading, AccentGreen, content, footer));
    }

    private string BuildEmailVerificationBody(string firstName, string verifyUrl, string language)
    {
        var sanitizedName = System.Web.HttpUtility.HtmlEncode(firstName);
        var sanitizedUrl = System.Web.HttpUtility.HtmlEncode(verifyUrl);
        var heading = L("VerifyEmailHeading", language);
        var greeting = L("VerifyEmailGreeting", language, sanitizedName);
        var body = L("VerifyEmailBody", language);
        var buttonText = L("VerifyEmailButton", language);
        var fallback = L("VerifyEmailFallback", language);
        var expiry = L("VerifyEmailExpiry", language);
        var footer = L("Footer", language);

        var button = BuildButton(buttonText, sanitizedUrl, AccentBlue);

        var content = $$"""
            <p style="margin: 0 0 16px; font-size: 16px; color: {{ColorText}}; line-height: 1.6;">{{greeting}}</p>
            <p style="margin: 0 0 8px; font-size: 15px; color: {{ColorText}}; line-height: 1.6;">{{body}}</p>
            {{button}}
            <p style="margin: 0 0 6px; font-size: 13px; color: {{ColorTextMuted}}; line-height: 1.5;">{{fallback}}</p>
            <p style="margin: 0 0 20px; font-size: 13px; color: {{AccentBlue}}; word-break: break-all; line-height: 1.5;"><a href="{{sanitizedUrl}}" style="color: {{AccentBlue}}; text-decoration: underline;">{{sanitizedUrl}}</a></p>
            <div style="margin-top: 24px; padding-top: 20px; border-top: 1px solid {{ColorBorder}};">
                <p style="margin: 0; font-size: 13px; color: {{ColorTextFaint}}; line-height: 1.5;">{{expiry}}</p>
            </div>
            """;

        return BuildEmailLayout(heading, AccentBlue, content, footer);
    }

    private string BuildReengagementEmailBody(string firstName, string verifyUrl, int validityDays, string language)
    {
        var sanitizedName = System.Web.HttpUtility.HtmlEncode(firstName);
        var sanitizedUrl = System.Web.HttpUtility.HtmlEncode(verifyUrl);
        var heading = L("ReengagementHeading", language);
        var greeting = L("ReengagementGreeting", language, sanitizedName);
        var apology = L("ReengagementBody", language);
        var buttonText = L("ReengagementButton", language);
        var bonus = L("ReengagementBonus", language);
        var signoff = L("ReengagementSignoff", language);
        var fallback = L("VerifyEmailFallback", language);
        var expiry = L("ReengagementExpiry", language, validityDays);
        var footer = L("Footer", language);

        var button = BuildButton(buttonText, sanitizedUrl, AccentGreen);

        var content = $$"""
            <p style="margin: 0 0 16px; font-size: 16px; color: {{ColorText}}; line-height: 1.6;">{{greeting}}</p>
            <p style="margin: 0 0 8px; font-size: 15px; color: {{ColorText}}; line-height: 1.6;">{{apology}}</p>
            {{button}}
            <p style="margin: 0 0 16px; font-size: 15px; color: {{ColorText}}; line-height: 1.6;">{{bonus}}</p>
            <p style="margin: 0 0 24px; font-size: 15px; color: {{ColorText}}; line-height: 1.6;">{{signoff}}</p>
            <p style="margin: 0 0 6px; font-size: 13px; color: {{ColorTextMuted}}; line-height: 1.5;">{{fallback}}</p>
            <p style="margin: 0 0 20px; font-size: 13px; color: {{AccentGreen}}; word-break: break-all; line-height: 1.5;"><a href="{{sanitizedUrl}}" style="color: {{AccentGreen}}; text-decoration: underline;">{{sanitizedUrl}}</a></p>
            <div style="margin-top: 24px; padding-top: 20px; border-top: 1px solid {{ColorBorder}};">
                <p style="margin: 0; font-size: 13px; color: {{ColorTextFaint}}; line-height: 1.5;">{{expiry}}</p>
            </div>
            """;

        return BuildEmailLayout(heading, AccentGreen, content, footer);
    }

    private string BuildOrderConfirmationBody(OrderConfirmationEmailDto order, string language)
    {
        var culture = new CultureInfo(language);
        static string E(string? value) => System.Web.HttpUtility.HtmlEncode(value ?? string.Empty);

        var amount = (order.AmountMinor / 100m).ToString("0.00", culture);
        var currency = order.Currency.ToUpperInvariant();
        var purchasedAt = order.PurchasedAt.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

        var heading = L("OrderHeading", language);
        var greeting = L("OrderGreeting", language, E(order.FirstName));
        var intro = L("OrderIntro", language);
        var footer = L("Footer", language);

        string Row(string labelKey, string value) => $$"""
            <tr>
                <td style="padding: 8px 0; font-size: 14px; color: {{ColorTextMuted}}; vertical-align: top; width: 45%;">{{L(labelKey, language)}}</td>
                <td style="padding: 8px 0; font-size: 14px; color: {{ColorText}}; font-weight: 600;">{{value}}</td>
            </tr>
            """;

        var rows = string.Concat(
            Row("OrderLabelProduct", E(order.PackageName)),
            Row("OrderLabelCredits", order.Credits.ToString(culture)),
            Row("OrderLabelAmount", $"{E(amount)} {E(currency)}"),
            Row("OrderLabelDate", E(purchasedAt)),
            Row("OrderLabelReference", E(order.OrderReference)));

        var validity = L("OrderValidity", language, order.CreditValidityYears);
        var waiver = order.WithdrawalWaiverAcceptedAt is { } waivedAt
            ? L("OrderWaiver", language, waivedAt.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture))
            : L("OrderWaiverUnrecorded", language);

        var termsUrl = E(new Uri(_options.FrontendBaseUrl, "/terms").ToString());
        var termsLink = L("OrderTerms", language, $"<a href=\"{termsUrl}\" style=\"color: {AccentGreen}; text-decoration: underline;\">{termsUrl}</a>");

        // Seller identity: only the parts that are configured.
        var sellerLines = new List<string> { E(order.SellerName) };
        if (!string.IsNullOrWhiteSpace(order.OrgNumber))
        {
            sellerLines.Add($"{E(L("OrderLabelOrgNumber", language))} {E(order.OrgNumber)}");
        }

        if (!string.IsNullOrWhiteSpace(order.SellerAddress))
        {
            sellerLines.Add(E(order.SellerAddress));
        }

        if (!string.IsNullOrWhiteSpace(order.SellerEmail))
        {
            sellerLines.Add(E(order.SellerEmail));
        }

        var seller = string.Join("<br>", sellerLines);

        var content = $$"""
            <p style="margin: 0 0 16px; font-size: 16px; color: {{ColorText}}; line-height: 1.6;">{{greeting}}</p>
            <p style="margin: 0 0 20px; font-size: 15px; color: {{ColorText}}; line-height: 1.6;">{{intro}}</p>
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="border-top: 1px solid {{ColorBorder}}; border-bottom: 1px solid {{ColorBorder}}; margin-bottom: 20px;">
                {{rows}}
            </table>
            <p style="margin: 0 0 12px; font-size: 14px; color: {{ColorText}}; line-height: 1.6;">{{validity}}</p>
            <p style="margin: 0 0 12px; font-size: 14px; color: {{ColorText}}; line-height: 1.6;">{{waiver}}</p>
            <p style="margin: 0 0 20px; font-size: 14px; color: {{ColorText}}; line-height: 1.6;">{{termsLink}}</p>
            <div style="margin-top: 24px; padding-top: 20px; border-top: 1px solid {{ColorBorder}};">
                <p style="margin: 0 0 4px; font-size: 13px; color: {{ColorTextMuted}}; font-weight: 600;">{{L("OrderSellerHeading", language)}}</p>
                <p style="margin: 0; font-size: 13px; color: {{ColorTextFaint}}; line-height: 1.5;">{{seller}}</p>
            </div>
            """;

        return BuildEmailLayout(heading, AccentGreen, content, footer);
    }

    // ──────────────────────────────────────────────
    // Logging
    // ──────────────────────────────────────────────

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sending {EmailType} email to {RecipientEmail} via SMTP")]
    private partial void LogSendingEmail(string emailType, string recipientEmail);

    [LoggerMessage(Level = LogLevel.Information, Message = "Email sent to {RecipientEmail} via SMTP")]
    private partial void LogEmailSent(string recipientEmail);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to send email to {RecipientEmail}: {ExceptionType} - {ErrorMessage}")]
    private partial void LogEmailFailed(string recipientEmail, string exceptionType, string errorMessage);
}