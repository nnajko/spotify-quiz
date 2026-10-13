using Domain.Enums;

namespace Application.Common.Interfaces;

/// <summary>
/// Automated moderation settings exposed to the Application layer.
/// Backed by Infrastructure's IOptions&lt;ModerationOptions&gt; binding to the "Moderation" appsettings section.
/// </summary>
public interface IModerationSettings
{
    /// <summary>Off, Shadow (record only) or Auto.</summary>
    ModerationMode Mode { get; }

    /// <summary>Minimum AI confidence (0–1) needed to approve or request changes automatically.</summary>
    double AutoApproveMinConfidence { get; }

    /// <summary>The Gemini model used for reviews.</summary>
    string ModelName { get; }
}
