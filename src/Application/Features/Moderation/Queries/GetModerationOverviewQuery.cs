using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Moderation.Text;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Moderation.Queries;

/// <summary>
/// Moderation settings and "shadow results": how the automated decisions compare with what admins decided.
/// Admin only (enforced at the endpoint).
/// </summary>
public sealed record GetModerationOverviewQuery : IQuery<ModerationOverviewDto>
{
    public int Days { get; init; } = 30;
}

internal sealed class GetModerationOverviewQueryHandler(
    IApplicationDbContext context,
    IModerationSettings settings
) : IQueryHandler<GetModerationOverviewQuery, ModerationOverviewDto>
{
    private const int MaxReviews = 5000;
    private const int MaxDisagreements = 50;

    public async Task<Result<ModerationOverviewDto>> Handle(GetModerationOverviewQuery query, CancellationToken cancellationToken = default)
    {
        var days = Math.Clamp(query.Days, 1, 365);
        var since = DateTimeOffset.UtcNow.AddDays(-days);

        var reviews = await context.QuizModerationReviews
            .AsNoTracking()
            .Where(r => r.Created >= since)
            .OrderByDescending(r => r.Created)
            .Take(MaxReviews)
            .Select(r => new
            {
                r.QuizId,
                r.Created,
                r.FinalDecision,
                r.AiConfidence,
                r.AiCategoriesJson,
                r.AiReasonForAdmin,
                r.WordListHitCount
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var quizIds = reviews.Select(r => r.QuizId).Distinct().ToList();

        // Quizzes an admin decided on (ReviewedById is only set by a human approve/reject).
        var humanDecisions = await context.Quizzes
            .AsNoTracking()
            .Where(q => quizIds.Contains(q.Id)
                        && q.ReviewedById != null
                        && q.ReviewedAt != null
                        && (q.PublicationStatus == PublicationStatus.Approved || q.PublicationStatus == PublicationStatus.Rejected))
            .Select(q => new { q.Id, q.Title, q.PublicationStatus, ReviewedAt = q.ReviewedAt!.Value })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int agreements = 0, disagreements = 0, deferred = 0;
        var disagreementList = new List<ModerationDisagreementDto>();

        foreach (var human in humanDecisions)
        {
            // The automated decision the admin would have seen: the latest review before their decision.
            var review = reviews.FirstOrDefault(r => r.QuizId == human.Id && r.Created <= human.ReviewedAt);
            if (review is null)
            {
                continue;
            }

            if (review.FinalDecision == ModerationDecision.NeedsHuman)
            {
                deferred++;
                continue;
            }

            var humanApproved = human.PublicationStatus == PublicationStatus.Approved;
            var aiApproved = review.FinalDecision == ModerationDecision.Approve;
            if (humanApproved == aiApproved)
            {
                agreements++;
                continue;
            }

            disagreements++;
            if (disagreementList.Count < MaxDisagreements)
            {
                disagreementList.Add(new ModerationDisagreementDto
                {
                    QuizId = human.Id,
                    QuizTitle = human.Title,
                    AiDecision = review.FinalDecision.ToString(),
                    AiConfidence = review.AiConfidence,
                    AiCategories = ModerationReviewMapper.ReadList<string>(review.AiCategoriesJson),
                    AiReasonForAdmin = review.AiReasonForAdmin,
                    WordListHitCount = review.WordListHitCount,
                    HumanDecision = human.PublicationStatus.ToString(),
                    ReviewedAt = human.ReviewedAt
                });
            }
        }

        var terms = await context.ModerationTerms
            .AsNoTracking()
            .GroupBy(t => t.Kind)
            .Select(g => new { Kind = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var compared = agreements + disagreements;
        return new ModerationOverviewDto
        {
            Mode = settings.Mode.ToString(),
            AutoApproveMinConfidence = settings.AutoApproveMinConfidence,
            ModelName = settings.ModelName,
            BuiltInDenyTermCount = ModerationWordLists.Deny.Count,
            CustomDenyTermCount = terms.FirstOrDefault(t => t.Kind == ModerationTermKind.Deny)?.Count ?? 0,
            CustomAllowTermCount = terms.FirstOrDefault(t => t.Kind == ModerationTermKind.Allow)?.Count ?? 0,
            Days = days,
            ReviewsInPeriod = reviews.Count,
            WouldApprove = reviews.Count(r => r.FinalDecision == ModerationDecision.Approve),
            WouldRequestChanges = reviews.Count(r => r.FinalDecision == ModerationDecision.RequestChanges),
            WouldLeaveForHuman = reviews.Count(r => r.FinalDecision == ModerationDecision.NeedsHuman),
            Compared = compared,
            Agreements = agreements,
            Disagreements = disagreements,
            DeferredToHuman = deferred,
            AgreementRate = compared == 0 ? null : (double)agreements / compared,
            DisagreementList = disagreementList
        };
    }
}
