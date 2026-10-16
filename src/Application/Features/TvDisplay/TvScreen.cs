using System.Security.Cryptography;

using Application.Features.RemoteControl;

namespace Application.Features.TvDisplay;

/// <summary>
/// A TV (or any big screen) showing quizlas.se/tv. It shows a pairing code until a host pairs it
/// with their live game; from then on it is a display-only client for that game.
/// </summary>
public sealed class TvScreen(Guid id, string connectionId, DateTimeOffset now)
{
    private readonly Lock _lock = new();
    private string? _connectionId = connectionId;
    private string? _gameCode;
    private DateTimeOffset _lastActivityAt = now;

    public Guid Id { get; } = id;

    /// <summary>Secret the TV keeps to resume after its browser sleeps or reloads.</summary>
    public string ScreenKey { get; } = RemoteSecrets.Create();

    public string? ConnectionId
    {
        get { lock (_lock) { return _connectionId; } }
    }

    /// <summary>The live game this TV shows, or null while it shows a pairing code.</summary>
    public string? GameCode
    {
        get { lock (_lock) { return _gameCode; } }
    }

    public DateTimeOffset LastActivityAt
    {
        get { lock (_lock) { return _lastActivityAt; } }
    }

    public bool IsScreenKey(string? key) =>
        key is not null
        && CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(key),
            System.Text.Encoding.UTF8.GetBytes(ScreenKey));

    public void Attach(string connectionId, DateTimeOffset now)
    {
        lock (_lock)
        {
            _connectionId = connectionId;
            _lastActivityAt = now;
        }
    }

    /// <summary>Marks the TV as disconnected if <paramref name="connectionId"/> is its current connection.</summary>
    public bool Detach(string connectionId, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_connectionId != connectionId)
            {
                return false;
            }

            _connectionId = null;
            _lastActivityAt = now;
            return true;
        }
    }

    internal void PairWith(string gameCode, DateTimeOffset now)
    {
        lock (_lock)
        {
            _gameCode = gameCode;
            _lastActivityAt = now;
        }
    }

    internal void Unpair(DateTimeOffset now)
    {
        lock (_lock)
        {
            _gameCode = null;
            _lastActivityAt = now;
        }
    }

    public void Touch(DateTimeOffset now)
    {
        lock (_lock)
        {
            _lastActivityAt = now;
        }
    }
}
