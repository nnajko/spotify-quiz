namespace Application.Common.DTOs;

/// <summary>The handle returned to the player when they start a quiz session, used to mark completion later.</summary>
public sealed record QuizPlaySessionDto
{
    public required Guid SessionId { get; init; }
}
