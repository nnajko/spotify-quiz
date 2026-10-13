using Application.Common.Interfaces;

using Domain.Enums;

namespace Application.Features.Moderation;

/// <summary>
/// Combines the deterministic checks, word list and AI verdict into one decision, and decides what to do
/// about it in the current mode. Kept pure so every rule is unit-tested.
/// </summary>
internal static class ModerationDecisionPolicy
{
    /// <summary>
    /// The combined decision. Approve requires all of: deterministic checks passed, no word-list hits,
    /// and an AI approve at or above the confidence threshold. A missing or unparseable AI verdict can never approve.
    /// </summary>
    public static ModerationDecision Decide(
        bool deterministicPassed,
        int wordListHitCount,
        ModerationAiVerdict? ai,
        double minConfidence)
    {
        var confident = ai is not null && ai.Confidence >= minConfidence;

        if (wordListHitCount > 0)
        {
            // A word-list hit never auto-approves. It can still go back to the owner when the AI is sure there's a problem.
            return confident && ai!.Decision == ModerationDecision.RequestChanges
                ? ModerationDecision.RequestChanges
                : ModerationDecision.NeedsHuman;
        }

        if (!deterministicPassed)
        {
            // Structural problems the owner can fix (missing answers, empty sections) - unless the AI also saw
            // something that needs a human.
            return ai?.Decision == ModerationDecision.NeedsHuman
                ? ModerationDecision.NeedsHuman
                : ModerationDecision.RequestChanges;
        }

        if (ai is null || !confident)
        {
            return ModerationDecision.NeedsHuman;
        }

        return ai.Decision;
    }

    /// <summary>
    /// What to do with the quiz for a decision in the given mode.
    /// </summary>
    public static ModerationAction ActionFor(ModerationMode mode, ModerationDecision decision) =>
        mode != ModerationMode.Auto
            ? ModerationAction.None
            : decision switch
            {
                ModerationDecision.Approve => ModerationAction.AutoApproved,
                ModerationDecision.RequestChanges => ModerationAction.ChangesRequested,
                _ => ModerationAction.LeftForHuman
            };
}
