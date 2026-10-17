namespace Application.Common.Interfaces;

/// <summary>
/// In-memory record of each signed-in user's latest API request (not persisted, reset on
/// restart). An open Quizlas tab polls the API every few seconds while a quiz is generating,
/// so a recent request means the user will see the in-app notification.
/// </summary>
public interface IUserPresence
{
    void Touch(Guid userId, DateTimeOffset now);

    /// <summary>Whether the user made a request within <paramref name="window"/> before <paramref name="now"/>.</summary>
    bool IsActive(Guid userId, DateTimeOffset now, TimeSpan window);
}
