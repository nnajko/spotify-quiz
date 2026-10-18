namespace Application.Common.DTOs;

public sealed record ContactMessageDto
{
    public required Guid Id { get; init; }
    public required string Email { get; init; }
    public required string Message { get; init; }

    /// <summary>"Contact" or "Feedback".</summary>
    public required string Kind { get; init; }

    /// <summary>Feedback only: 1 (🙁) to 4 (😍).</summary>
    public int? Rating { get; init; }

    /// <summary>Feedback only: the page it was sent from.</summary>
    public string? PagePath { get; init; }

    /// <summary>Feedback only: "mobile" or "desktop".</summary>
    public string? DeviceKind { get; init; }
    public string? ClientIp { get; init; }
    public required bool IsRead { get; init; }
    public DateTimeOffset? ReadAt { get; init; }
    public required DateTimeOffset Created { get; init; }
}