using Application.Common.Interfaces;

using Domain.Enums;

using Infrastructure.Options;

using Microsoft.Extensions.Options;

namespace Infrastructure.Services;

internal sealed class ModerationSettings(
    IOptions<ModerationOptions> options,
    IOptions<GeminiOptions> geminiOptions
) : IModerationSettings
{
    public ModerationMode Mode => options.Value.Mode;

    public double AutoApproveMinConfidence => options.Value.AutoApproveMinConfidence;

    public string ModelName => string.IsNullOrWhiteSpace(options.Value.ModelName)
        ? geminiOptions.Value.ModelName
        : options.Value.ModelName;
}
