namespace Application.Common.Interfaces;

public interface ICurrentUser
{
    /// <summary>
    /// Gets the current user's ID, or null if not authenticated.
    /// </summary>
    Guid? UserId { get; }

    /// <summary>
    /// Gets the current user's display name.
    /// </summary>
    string? Name { get; }

    /// <summary>
    /// Gets a value indicating whether the current user is authenticated.
    /// </summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// Gets a value indicating whether the current user has admin privileges.
    /// </summary>
    bool IsAdmin { get; }
}