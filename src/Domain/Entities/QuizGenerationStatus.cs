using Domain.Enums;

namespace Domain.Entities;

public class QuizGenerationStatus
{
    public Guid QuizId { get; init; }
    public required Guid OwnerId { get; init; }
    public GenerationPhase Phase { get; set; } = GenerationPhase.Queued;
    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
}
