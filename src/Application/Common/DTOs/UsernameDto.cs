namespace Application.Common.DTOs;

public sealed record UsernameDto
{
    /// <summary>The user's claimed username, or null if they haven't set one.</summary>
    public required string? Username { get; init; }
}
