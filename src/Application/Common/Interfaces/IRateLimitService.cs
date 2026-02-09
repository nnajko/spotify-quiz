namespace Application.Common.Interfaces;

/// <summary>
/// Service for rate limiting requests based on client identifier (IP address, user ID, etc.).
/// </summary>
public interface IRateLimitService
{
    /// <summary>
    /// Checks if the given identifier has exceeded the rate limit.
    /// </summary>
    /// <param name="key">The rate limit key (e.g., "register", "contact").</param>
    /// <param name="identifier">The client identifier (e.g., IP address).</param>
    /// <param name="maxRequests">Maximum number of requests allowed in the time window.</param>
    /// <param name="windowMinutes">The time window in minutes.</param>
    /// <returns>True if rate limited, false otherwise.</returns>
    bool IsRateLimited(string key, string identifier, int maxRequests, int windowMinutes);

    /// <summary>
    /// Records a request for rate limiting purposes.
    /// </summary>
    /// <param name="key">The rate limit key (e.g., "register", "contact").</param>
    /// <param name="identifier">The client identifier (e.g., IP address).</param>
    void RecordRequest(string key, string identifier);
}
