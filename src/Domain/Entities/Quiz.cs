using System.Collections.ObjectModel;

using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

public class Quiz : BaseAuditableEntity
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string DecisiveQuestion { get; init; }
    public required string DecisiveAnswer { get; init; }

    /// <summary>
    /// The publication status of the quiz (Draft, PendingApproval, Approved, Rejected).
    /// </summary>
    public PublicationStatus PublicationStatus { get; set; } = PublicationStatus.Draft;

    /// <summary>
    /// The reason for rejection, if the quiz was rejected by an admin.
    /// </summary>
    public string? RejectionReason { get; set; }

    /// <summary>
    /// When the quiz was reviewed (approved or rejected) by an admin.
    /// </summary>
    public DateTimeOffset? ReviewedAt { get; set; }

    /// <summary>
    /// The admin who reviewed (approved or rejected) the quiz.
    /// </summary>
    public Guid? ReviewedById { get; set; }

    /// <summary>
    /// Navigation property to the admin who reviewed this quiz.
    /// </summary>
    public User? ReviewedBy { get; init; }

    /// <summary>
    /// The user who owns this quiz. Null for system quizzes.
    /// </summary>
    public Guid? OwnerId { get; init; }

    /// <summary>
    /// Navigation property to the owner user.
    /// </summary>
    public User? Owner { get; init; }

    public Collection<Section> Sections { get; init; } = [];

    /// <summary>
    /// Whether this quiz is publicly visible (derived from PublicationStatus).
    /// </summary>
    public bool IsPublic => PublicationStatus == PublicationStatus.Approved;
}