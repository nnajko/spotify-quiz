using Application.Common.Interfaces;

using Infrastructure.Options;

using Microsoft.Extensions.Options;

namespace Infrastructure.Services;

internal sealed class ContactEmailSettings(IOptions<SesOptions> options) : IContactEmailSettings
{
    public bool SendEmailNotifications => options.Value.SendEmailNotifications;
}