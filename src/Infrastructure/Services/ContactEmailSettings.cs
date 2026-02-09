using Application.Common.Interfaces;

using Infrastructure.Options;

using Microsoft.Extensions.Options;

namespace Infrastructure.Services;

internal sealed class ContactEmailSettings(IOptions<SmtpOptions> options) : IContactEmailSettings
{
    public bool SendEmailNotifications => options.Value.SendEmailNotifications;
}
