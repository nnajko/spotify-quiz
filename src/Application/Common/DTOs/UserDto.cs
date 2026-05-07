using Domain.Enums;

namespace Application.Common.DTOs;

public sealed record UserDto
{
    public required Guid Id { get; init; }
    public required string Email { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required UserRole Role { get; init; }
    public required string LanguagePreference { get; init; }

    /// <summary>
    /// Approximate timestamp of the user's most recent authenticated request. Updated by
    /// the LastSeen middleware with a 5-minute debounce.
    /// </summary>
    public DateTimeOffset? LastSeenAt { get; init; }
}