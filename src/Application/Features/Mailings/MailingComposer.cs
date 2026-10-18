using System.Globalization;

using Application.Common.Interfaces;
using Application.Features.DailyChallenges;

using Domain.Entities;
using Domain.Enums;

namespace Application.Features.Mailings;

/// <summary>
/// Turns a mailing into the email one user receives: variables, the markup body, the footer
/// with the personal unsubscribe link, and the List-Unsubscribe targets.
/// </summary>
public sealed class MailingComposer(
    IEmailService emailService,
    IMailingSettings settings,
    IMailingUnsubscribeTokens tokens)
{
    private static readonly CultureInfo Swedish = CultureInfo.GetCultureInfo("sv-SE");

    /// <summary>The terms-change notice period announced in the email ({villkorsdatum}).</summary>
    public const int TermsNoticeDays = 30;

    public EmailPreview Compose(string subject, string preheader, string body, Guid userId, string firstName, DateTimeOffset sentOn)
    {
        var values = Variables(firstName, sentOn);
        var rendered = MailingMarkup.Render(body, settings.FrontendBaseUrl);
        var heading = MailingMarkup.ApplyVariables(rendered.Heading ?? subject, values, htmlEncode: false);
        var html = MailingMarkup.ApplyVariables(rendered.Html, values, htmlEncode: true);

        return emailService.RenderMailingEmail(new MailingEmailContent(
            MailingMarkup.ApplyVariables(subject, values, htmlEncode: false).Trim(),
            MailingMarkup.ApplyVariables(preheader, values, htmlEncode: false).Trim(),
            heading,
            html,
            Footer(userId)));
    }

    public EmailPreview Compose(Mailing mailing, Guid userId, string firstName, DateTimeOffset sentOn)
    {
        ArgumentNullException.ThrowIfNull(mailing);
        return Compose(mailing.Subject, mailing.Preheader, mailing.Body, userId, firstName, sentOn);
    }

    public MailingUnsubscribe Unsubscribe(Guid userId)
    {
        var oneClick = settings.ApiBaseUrl is { } api
            ? new Uri(api, $"/api/mailings/unsubscribe?token={Uri.EscapeDataString(tokens.Create(userId))}")
            : null;
        return new MailingUnsubscribe(oneClick, settings.ContactEmail);
    }

    public Uri UnsubscribePage(Guid userId) =>
        new(settings.FrontendBaseUrl, $"/avregistrera?token={Uri.EscapeDataString(tokens.Create(userId))}");

    /// <summary>The date the updated terms take effect: <see cref="TermsNoticeDays"/> after sending.</summary>
    /// <remarks>
    /// Uses <see cref="DailyChallengeCalendar"/> rather than the OS time zone database, which the
    /// Alpine container image may not have.
    /// </remarks>
    public static string TermsDateFor(DateTimeOffset sentOn) =>
        DailyChallengeCalendar.StockholmDate(sentOn).AddDays(TermsNoticeDays).ToString("d MMMM yyyy", Swedish);

    private Dictionary<string, string> Variables(string firstName, DateTimeOffset sentOn) => new()
    {
        [MailingMarkup.FirstName] = string.IsNullOrWhiteSpace(firstName) ? "där" : firstName.Trim(),
        [MailingMarkup.TermsDate] = TermsDateFor(sentOn),
        [MailingMarkup.PlayUrl] = new Uri(settings.FrontendBaseUrl, "/spela").AbsoluteUri,
        [MailingMarkup.CreateUrl] = new Uri(settings.FrontendBaseUrl, "/skapa").AbsoluteUri,
    };

    private string Footer(Guid userId)
    {
        var unsubscribe = MailingMarkup.Encode(UnsubscribePage(userId).AbsoluteUri);
        var contact = MailingMarkup.Encode(settings.ContactEmail);
        var business = MailingMarkup.Encode(settings.BusinessName);
        return $"""
            Du får det här mejlet eftersom du har ett konto på Quizlas.<br />
            <a href="{unsubscribe}" style="color: #6b7280; text-decoration: underline;">Avsluta prenumeration på nyheter</a><br />
            {business} · <a href="mailto:{contact}" style="color: #9ca3af; text-decoration: none;">{contact}</a>
            """;
    }
}

/// <summary>Who a mailing goes to (verified, not opted out; paying = has a completed purchase).</summary>
public static class MailingAudiences
{
    public static IQueryable<User> Users(IApplicationDbContext context, MailingAudience audience, Guid adminUserId)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (audience == MailingAudience.TestOnly)
        {
            return context.Users.Where(u => u.Id == adminUserId);
        }

        var users = context.Users.Where(u => u.EmailVerifiedOnUtc != null && u.NewsEmails);
        return audience == MailingAudience.Paying
            ? users.Where(u => context.ProcessedStripeEvents.Any(e => e.UserId == u.Id))
            : users;
    }

    /// <summary>
    /// How many recipients the next batch may contain: at most <paramref name="perMinute"/>, and
    /// never beyond the rolling 24-hour limit.
    /// </summary>
    public static int BatchSize(int perMinute, int dailyLimit, int sentLast24Hours) =>
        Math.Max(0, Math.Min(perMinute, dailyLimit - sentLast24Hours));

    public static string MaskEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0) return "***";
        var visible = Math.Min(2, at);
        return string.Concat(email.AsSpan(0, visible), "***", email.AsSpan(at));
    }
}
