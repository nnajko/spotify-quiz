using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Application.Features.Mailings;

/// <summary>A rendered mailing body: the heading (first top-level heading, if it opens the body) and the HTML.</summary>
public sealed record RenderedMailingBody(string? Heading, string Html);

/// <summary>
/// The small markup admins write mailings in, rendered to inline-styled email HTML.
/// <list type="bullet">
/// <item><c># Rubrik</c> – the first one becomes the email's heading, later ones a section heading</item>
/// <item><c>## Underrubrik</c></item>
/// <item><c>**fet**</c>, <c>[länktext](https://…)</c>, <c>- punkt</c>, <c>---</c> (linje)</item>
/// <item><c>[[Knapptext]](https://…)</c> on its own line – a button</item>
/// <item>Variables: <c>{förnamn}</c>, <c>{villkorsdatum}</c>, <c>{spelaUrl}</c>, <c>{skapaUrl}</c></item>
/// </list>
/// Everything is HTML-escaped before any markup is applied, links only allow http(s), mailto,
/// site paths and the URL variables, and variable values are escaped when filled in, so neither
/// the body nor a user's name can inject HTML.
/// </summary>
public static partial class MailingMarkup
{
    public const string FirstName = "{förnamn}";
    public const string TermsDate = "{villkorsdatum}";
    public const string PlayUrl = "{spelaUrl}";
    public const string CreateUrl = "{skapaUrl}";

    private const string TextColor = "#374151";
    private const string HeadingColor = "#111827";
    private const string LinkColor = "#059669";
    private const string ButtonColor = "#10b981";
    private const string BorderColor = "#e5e7eb";

    private const string ParagraphStyle = $"margin: 0 0 16px; font-size: 15px; color: {TextColor}; line-height: 1.6;";

    public static RenderedMailingBody Render(string markup, Uri siteBaseUrl)
    {
        ArgumentNullException.ThrowIfNull(siteBaseUrl);
        var lines = (markup ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var html = new StringBuilder();
        var paragraph = new List<string>();
        var list = new List<string>();
        string? heading = null;
        var isFirstBlock = true;

        void FlushParagraph()
        {
            if (paragraph.Count == 0) return;
            html.Append(CultureInfo.InvariantCulture, $"<p style=\"{ParagraphStyle}\">")
                .Append(string.Join("<br />", paragraph.Select(l => Inline(l, siteBaseUrl))))
                .Append("</p>");
            paragraph.Clear();
            isFirstBlock = false;
        }

        void FlushList()
        {
            if (list.Count == 0) return;
            html.Append(CultureInfo.InvariantCulture, $"<ul style=\"margin: 0 0 16px; padding-left: 22px; font-size: 15px; color: {TextColor}; line-height: 1.6;\">");
            foreach (var item in list)
            {
                html.Append("<li style=\"margin: 0 0 6px;\">").Append(Inline(item, siteBaseUrl)).Append("</li>");
            }

            html.Append("</ul>");
            list.Clear();
            isFirstBlock = false;
        }

        foreach (var raw in lines)
        {
            var line = raw.Trim();

            if (line.Length == 0)
            {
                FlushParagraph();
                FlushList();
                continue;
            }

            if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal))
            {
                FlushParagraph();
                list.Add(line[2..].Trim());
                continue;
            }

            FlushList();

            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                FlushParagraph();
                html.Append(CultureInfo.InvariantCulture, $"<h3 style=\"margin: 24px 0 8px; font-size: 17px; font-weight: 700; color: {HeadingColor}; line-height: 1.4;\">")
                    .Append(Inline(line[3..].Trim(), siteBaseUrl)).Append("</h3>");
                isFirstBlock = false;
                continue;
            }

            if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                FlushParagraph();
                var text = line[2..].Trim();
                if (isFirstBlock && heading is null)
                {
                    heading = text; // plain text; the layout escapes it
                }
                else
                {
                    html.Append(CultureInfo.InvariantCulture, $"<h2 style=\"margin: 28px 0 10px; font-size: 20px; font-weight: 700; color: {HeadingColor}; line-height: 1.3;\">")
                        .Append(Inline(text, siteBaseUrl)).Append("</h2>");
                }

                isFirstBlock = false;
                continue;
            }

            if (line is "---" or "***")
            {
                FlushParagraph();
                html.Append(CultureInfo.InvariantCulture, $"<hr style=\"border: none; border-top: 1px solid {BorderColor}; margin: 24px 0;\" />");
                isFirstBlock = false;
                continue;
            }

            var button = ButtonRegex().Match(line);
            if (button.Success)
            {
                FlushParagraph();
                var url = SafeUrl(button.Groups[2].Value, siteBaseUrl);
                var label = Encode(button.Groups[1].Value.Trim());
                html.Append(url is null
                    ? $"<p style=\"{ParagraphStyle}\">{label}</p>"
                    : $$"""<table role="presentation" cellpadding="0" cellspacing="0" style="margin: 24px auto; text-align: center;"><tr><td style="border-radius: 8px; background-color: {{ButtonColor}};"><a href="{{url}}" target="_blank" style="display: inline-block; padding: 14px 32px; font-size: 16px; font-weight: 600; color: #ffffff; text-decoration: none; border-radius: 8px; background-color: {{ButtonColor}};">{{label}}</a></td></tr></table>""");
                isFirstBlock = false;
                continue;
            }

            paragraph.Add(line);
        }

        FlushParagraph();
        FlushList();

        return new RenderedMailingBody(heading, html.ToString());
    }

    /// <summary>
    /// Fills in variables. With <paramref name="htmlEncode"/> the values are escaped for HTML
    /// (body); without, line breaks are removed (subject, plain-text heading).
    /// </summary>
    public static string ApplyVariables(string text, IReadOnlyDictionary<string, string> values, bool htmlEncode)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(values);
        var result = text;
        foreach (var (name, value) in values)
        {
            var safe = htmlEncode ? Encode(value) : value.Replace('\r', ' ').Replace('\n', ' ');
            result = result.Replace(name, safe, StringComparison.Ordinal);
        }

        return htmlEncode ? result : result.Replace('\r', ' ').Replace('\n', ' ');
    }

    /// <summary>Escapes the HTML-significant characters only, keeping å, ä, ö and emoji readable.</summary>
    public static string Encode(string value) =>
        (value ?? string.Empty)
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&#39;", StringComparison.Ordinal);

    private static string Inline(string text, Uri siteBaseUrl)
    {
        var encoded = Encode(text);
        encoded = BoldRegex().Replace(encoded, "<strong>$1</strong>");
        return LinkRegex().Replace(encoded, match =>
        {
            var url = SafeUrl(match.Groups[2].Value, siteBaseUrl);
            return url is null
                ? match.Groups[1].Value
                : $"<a href=\"{url}\" target=\"_blank\" style=\"color: {LinkColor}; text-decoration: underline;\">{match.Groups[1].Value}</a>";
        });
    }

    /// <summary>
    /// Allowed link targets: absolute http(s), mailto, a site path (made absolute) or a URL
    /// variable. The input is already HTML-escaped, so it can't break out of the attribute.
    /// Returns null for anything else (javascript:, data:, …), which then renders as text.
    /// </summary>
    private static string? SafeUrl(string encodedUrl, Uri siteBaseUrl)
    {
        var url = encodedUrl.Trim();
        if (url is PlayUrl or CreateUrl)
        {
            return url;
        }

        if (url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal))
        {
            return Encode(new Uri(siteBaseUrl, System.Net.WebUtility.HtmlDecode(url)).AbsoluteUri);
        }

        var decoded = System.Net.WebUtility.HtmlDecode(url);
        if (Uri.TryCreate(decoded, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeMailto))
        {
            return Encode(uri.AbsoluteUri);
        }

        return null;
    }

    [GeneratedRegex(@"^\[\[([^\]]+)\]\]\(([^)\s]+)\)$")]
    private static partial Regex ButtonRegex();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex BoldRegex();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)\)")]
    private static partial Regex LinkRegex();
}
