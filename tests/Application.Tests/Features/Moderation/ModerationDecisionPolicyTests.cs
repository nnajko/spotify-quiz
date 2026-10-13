using Application.Common.Interfaces;
using Application.Features.Moderation;

using Domain.Enums;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Moderation;

public sealed class ModerationDecisionPolicyTests
{
    private const double Threshold = 0.85;

    private static ModerationAiVerdict Verdict(ModerationDecision decision, double confidence) => new()
    {
        Decision = decision,
        Confidence = confidence,
        Categories = [],
        OffendingFields = [],
        ReasonForAdmin = "reason",
        FeedbackForUser = decision == ModerationDecision.Approve ? string.Empty : "fix it",
        ModelName = "test-model"
    };

    [Fact]
    public void Decide_ConfidentApproveOnCleanQuiz_Approves()
    {
        ModerationDecisionPolicy.Decide(true, 0, Verdict(ModerationDecision.Approve, 0.95), Threshold)
            .Should().Be(ModerationDecision.Approve);
    }

    [Fact]
    public void Decide_ApproveBelowThreshold_NeedsHuman()
    {
        ModerationDecisionPolicy.Decide(true, 0, Verdict(ModerationDecision.Approve, 0.84), Threshold)
            .Should().Be(ModerationDecision.NeedsHuman);
    }

    [Fact]
    public void Decide_WordListHit_NeverApproves_EvenWithFullConfidence()
    {
        ModerationDecisionPolicy.Decide(true, 1, Verdict(ModerationDecision.Approve, 1.0), Threshold)
            .Should().Be(ModerationDecision.NeedsHuman);
    }

    [Fact]
    public void Decide_WordListHitAndConfidentRequestChanges_RequestsChanges()
    {
        ModerationDecisionPolicy.Decide(true, 2, Verdict(ModerationDecision.RequestChanges, 0.9), Threshold)
            .Should().Be(ModerationDecision.RequestChanges);
    }

    [Fact]
    public void Decide_NoAiVerdict_NeedsHuman()
    {
        ModerationDecisionPolicy.Decide(true, 0, null, Threshold)
            .Should().Be(ModerationDecision.NeedsHuman);
    }

    [Fact]
    public void Decide_StructuralProblemsAndNoAiVerdict_RequestsChanges()
    {
        ModerationDecisionPolicy.Decide(false, 0, null, Threshold)
            .Should().Be(ModerationDecision.RequestChanges);
    }

    [Fact]
    public void Decide_StructuralProblemsOverrideAiApprove()
    {
        ModerationDecisionPolicy.Decide(false, 0, Verdict(ModerationDecision.Approve, 0.99), Threshold)
            .Should().Be(ModerationDecision.RequestChanges);
    }

    [Fact]
    public void Decide_StructuralProblemsButAiNeedsHuman_NeedsHuman()
    {
        ModerationDecisionPolicy.Decide(false, 0, Verdict(ModerationDecision.NeedsHuman, 0.99), Threshold)
            .Should().Be(ModerationDecision.NeedsHuman);
    }

    [Theory]
    [InlineData(ModerationDecision.RequestChanges, 0.9, ModerationDecision.RequestChanges)]
    [InlineData(ModerationDecision.RequestChanges, 0.5, ModerationDecision.NeedsHuman)]
    [InlineData(ModerationDecision.NeedsHuman, 0.99, ModerationDecision.NeedsHuman)]
    public void Decide_FollowsConfidentAiDecisionOnCleanQuiz(ModerationDecision ai, double confidence, ModerationDecision expected)
    {
        ModerationDecisionPolicy.Decide(true, 0, Verdict(ai, confidence), Threshold).Should().Be(expected);
    }

    [Theory]
    [InlineData(ModerationMode.Off, ModerationDecision.Approve, ModerationAction.None)]
    [InlineData(ModerationMode.Shadow, ModerationDecision.Approve, ModerationAction.None)]
    [InlineData(ModerationMode.Shadow, ModerationDecision.RequestChanges, ModerationAction.None)]
    [InlineData(ModerationMode.Auto, ModerationDecision.Approve, ModerationAction.AutoApproved)]
    [InlineData(ModerationMode.Auto, ModerationDecision.RequestChanges, ModerationAction.ChangesRequested)]
    [InlineData(ModerationMode.Auto, ModerationDecision.NeedsHuman, ModerationAction.LeftForHuman)]
    public void ActionFor_MapsDecisionPerMode(ModerationMode mode, ModerationDecision decision, ModerationAction expected)
    {
        ModerationDecisionPolicy.ActionFor(mode, decision).Should().Be(expected);
    }
}
