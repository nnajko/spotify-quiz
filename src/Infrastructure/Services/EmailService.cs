using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Mail;

using Application.Common.Interfaces;

using Infrastructure.Options;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SharedKernel;
using SharedKernel.Errors;

namespace Infrastructure.Services;

internal sealed partial class EmailService(
    IOptions<SmtpOptions> smtpOptions,
    ILogger<EmailService> logger
) : IEmailService
{
    private readonly SmtpOptions _options = smtpOptions.Value;

    // Simple in-memory rate limiting: IP -> list of submission timestamps
    private static readonly ConcurrentDictionary<string, List<DateTimeOffset>> _rateLimitCache = new();
    private const int MaxSubmissionsPerHour = 3;
    private static readonly TimeSpan RateLimitWindow = TimeSpan.FromHours(1);

    public async Task<Result> SendContactEmailAsync(
        string senderEmail,
        string message,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        LogAttemptingToSendEmail(senderEmail, _options.ToEmail, _options.Host, _options.Port, _options.UseSsl);

        // Check rate limit
        if (!string.IsNullOrEmpty(clientIp) && IsRateLimited(clientIp))
        {
            LogRateLimited(clientIp);
            // Return success to not reveal rate limiting to potential bots
            return Result.Success();
        }

        try
        {
            LogCreatingSmtpClient(_options.Host, _options.Port, _options.UseSsl, _options.Username);

            using var smtpClient = new SmtpClient(_options.Host, _options.Port)
            {
                Credentials = new NetworkCredential(_options.Username, _options.Password),
                EnableSsl = _options.UseSsl
            };

            LogCreatingMailMessage(_options.FromEmail, _options.FromName, _options.ToEmail, senderEmail);

            using var mailMessage = new MailMessage
            {
                From = new MailAddress(_options.FromEmail, _options.FromName),
                Subject = $"Contact Form Submission from {senderEmail}",
                Body = BuildEmailBody(senderEmail, message, clientIp),
                IsBodyHtml = true
            };

            mailMessage.To.Add(_options.ToEmail);
            mailMessage.ReplyToList.Add(new MailAddress(senderEmail));

            LogSendingEmail();
            await smtpClient.SendMailAsync(mailMessage, cancellationToken).ConfigureAwait(false);

            // Record successful submission for rate limiting
            if (!string.IsNullOrEmpty(clientIp))
            {
                RecordSubmission(clientIp);
            }

            LogEmailSent(senderEmail, _options.ToEmail);
            return Result.Success();
        }
        catch (SmtpException ex)
        {
            LogSmtpException(senderEmail, ex.StatusCode.ToString(), ex.Message, ex.InnerException?.Message ?? "None");
            return Result.Failure(ContactErrors.EmailSendFailed);
        }
#pragma warning disable CA1031 // Catch general exception to handle all email failures gracefully
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogGeneralException(senderEmail, ex.GetType().Name, ex.Message, ex.InnerException?.Message ?? "None", ex.StackTrace ?? "No stack trace");
            return Result.Failure(ContactErrors.EmailSendFailed);
        }
    }

    private static string BuildEmailBody(string senderEmail, string message, string? clientIp)
    {
        var sanitizedMessage = System.Web.HttpUtility.HtmlEncode(message).Replace("\n", "<br>", StringComparison.Ordinal);
        var timestamp = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var ipAddress = clientIp ?? "Unknown";

        return $$"""
            <!DOCTYPE html>
            <html>
            <head>
                <style>
                    body { font-family: Arial, sans-serif; line-height: 1.6; color: #333; }
                    .container { max-width: 600px; margin: 0 auto; padding: 20px; }
                    .header { background-color: #1DB954; color: white; padding: 20px; border-radius: 8px 8px 0 0; }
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
                            <a href="mailto:{{senderEmail}}">{{senderEmail}}</a>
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

    private static bool IsRateLimited(string clientIp)
    {
        CleanupOldEntries();

        if (!_rateLimitCache.TryGetValue(clientIp, out var submissions))
        {
            return false;
        }

        var recentSubmissions = submissions.Count(s => s > DateTimeOffset.UtcNow - RateLimitWindow);
        return recentSubmissions >= MaxSubmissionsPerHour;
    }

    private static void RecordSubmission(string clientIp)
    {
        var submissions = _rateLimitCache.GetOrAdd(clientIp, _ => []);
        lock (submissions)
        {
            submissions.Add(DateTimeOffset.UtcNow);
        }
    }

    private static void CleanupOldEntries()
    {
        var cutoff = DateTimeOffset.UtcNow - RateLimitWindow;

        foreach (var kvp in _rateLimitCache)
        {
            lock (kvp.Value)
            {
                kvp.Value.RemoveAll(s => s < cutoff);
            }

            if (kvp.Value.Count == 0)
            {
                _rateLimitCache.TryRemove(kvp.Key, out _);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Contact email sent from {SenderEmail} to {RecipientEmail}")]
    private partial void LogEmailSent(string senderEmail, string recipientEmail);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rate limited contact form submission from IP {ClientIp}")]
    private partial void LogRateLimited(string clientIp);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Attempting to send contact email from {SenderEmail} to {RecipientEmail} via {SmtpHost}:{SmtpPort} (SSL: {UseSsl})")]
    private partial void LogAttemptingToSendEmail(string senderEmail, string recipientEmail, string smtpHost, int smtpPort, bool useSsl);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Creating SMTP client: Host={SmtpHost}, Port={SmtpPort}, SSL={UseSsl}, Username={Username}")]
    private partial void LogCreatingSmtpClient(string smtpHost, int smtpPort, bool useSsl, string username);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Creating mail message: From={FromEmail} ({FromName}), To={ToEmail}, ReplyTo={ReplyToEmail}")]
    private partial void LogCreatingMailMessage(string fromEmail, string fromName, string toEmail, string replyToEmail);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sending email via SMTP...")]
    private partial void LogSendingEmail();

    [LoggerMessage(Level = LogLevel.Error, Message = "SMTP error sending contact email from {SenderEmail}: StatusCode={StatusCode}, Message={ErrorMessage}, InnerException={InnerException}")]
    private partial void LogSmtpException(string senderEmail, string statusCode, string errorMessage, string innerException);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error sending contact email from {SenderEmail}: ExceptionType={ExceptionType}, Message={ErrorMessage}, InnerException={InnerException}, StackTrace={StackTrace}")]
    private partial void LogGeneralException(string senderEmail, string exceptionType, string errorMessage, string innerException, string stackTrace);
}
