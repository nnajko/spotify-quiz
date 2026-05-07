namespace Application.Common.DTOs;

public enum BackfillState
{
    Idle,
    Running,
    Completed,
    Failed
}

public sealed record BackfillStatusDto
{
    public required BackfillState State { get; init; }
    public DateTimeOffset? StartedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
    public int Total { get; init; }
    public int Processed { get; init; }
    public int Updated { get; init; }
    public int NoMatch { get; init; }
    public string? ErrorMessage { get; init; }
}
