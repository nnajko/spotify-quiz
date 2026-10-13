using Application.Common.Interfaces;

using Infrastructure.Options;

using Microsoft.Extensions.Options;

namespace Infrastructure.Services;

internal sealed class ReengagementSettings(IOptions<ReengagementOptions> options) : IReengagementSettings
{
    public int BatchSize => options.Value.BatchSize;
    public int BatchIntervalMinutes => options.Value.BatchIntervalMinutes;
    public int MaxAttempts => options.Value.MaxAttempts;
    public int TokenValidityDays => options.Value.TokenValidityDays;
}
