using System.Buffers.Text;
using System.Security.Cryptography;

using SharedKernel;

namespace Application.Features.RemoteControl;

/// <summary>
/// Links one host screen to the host's phone(s) acting as remote controls. The screen proves
/// ownership with <see cref="ScreenKey"/> (to resume after a reconnect), each remote with its
/// own remote key returned when it paired. Thread-safe: hub calls arrive concurrently.
/// </summary>
public sealed class RemoteSession
{
    private readonly Lock _lock = new();

    // remote key -> current connection id (null while that remote is disconnected)
    private readonly Dictionary<string, string?> _remotes = new(StringComparer.Ordinal);

    internal RemoteSession(Guid id, string screenConnectionId, DateTimeOffset now)
    {
        Id = id;
        ScreenKey = RemoteSecrets.Create();
        _screenConnectionId = screenConnectionId;
        _lastActivityAt = now;
    }

    public Guid Id { get; }

    /// <summary>Secret held by the screen, used to resume the session on a new connection.</summary>
    public string ScreenKey { get; }

    private string? _screenConnectionId;
    private RemoteStatus? _lastStatus;
    private DateTimeOffset _lastActivityAt;

    public string? ScreenConnectionId
    {
        get { lock (_lock) { return _screenConnectionId; } }
    }

    public RemoteStatus? LastStatus
    {
        get { lock (_lock) { return _lastStatus; } }
    }

    public DateTimeOffset LastActivityAt
    {
        get { lock (_lock) { return _lastActivityAt; } }
    }

    public bool IsScreen(string connectionId)
    {
        lock (_lock)
        {
            return _screenConnectionId == connectionId;
        }
    }

    public bool IsScreenKey(string? screenKey) =>
        screenKey is not null && CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(screenKey), System.Text.Encoding.UTF8.GetBytes(ScreenKey));

    public void AttachScreen(string connectionId, DateTimeOffset now)
    {
        lock (_lock)
        {
            _screenConnectionId = connectionId;
            _lastActivityAt = now;
        }
    }

    /// <summary>Returns true if <paramref name="connectionId"/> was the screen and is now detached.</summary>
    public bool DetachScreen(string connectionId, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_screenConnectionId != connectionId)
            {
                return false;
            }

            _screenConnectionId = null;
            _lastActivityAt = now;
            return true;
        }
    }

    /// <summary>Registers a newly paired remote and returns its secret key for resuming.</summary>
    internal string AddRemote(string connectionId, DateTimeOffset now)
    {
        var remoteKey = RemoteSecrets.Create();
        lock (_lock)
        {
            _remotes[remoteKey] = connectionId;
            _lastActivityAt = now;
        }

        return remoteKey;
    }

    /// <summary>Rebinds a previously paired remote (page reload or network drop) to a new connection.</summary>
    public bool ResumeRemote(string? remoteKey, string connectionId, DateTimeOffset now)
    {
        if (remoteKey is null)
        {
            return false;
        }

        lock (_lock)
        {
            if (!_remotes.ContainsKey(remoteKey))
            {
                return false;
            }

            _remotes[remoteKey] = connectionId;
            _lastActivityAt = now;
            return true;
        }
    }

    public bool IsRemote(string connectionId)
    {
        lock (_lock)
        {
            return _remotes.ContainsValue(connectionId);
        }
    }

    /// <summary>Marks a remote connection as gone; its key stays valid for resuming.</summary>
    public bool DetachRemote(string connectionId, DateTimeOffset now)
    {
        lock (_lock)
        {
            var key = _remotes.FirstOrDefault(r => r.Value == connectionId).Key;
            if (key is null)
            {
                return false;
            }

            _remotes[key] = null;
            _lastActivityAt = now;
            return true;
        }
    }

    public int ConnectedRemoteCount
    {
        get
        {
            lock (_lock)
            {
                return _remotes.Values.Count(c => c is not null);
            }
        }
    }

    public IReadOnlyList<string> RemoteConnectionIds
    {
        get
        {
            lock (_lock)
            {
                return [.. _remotes.Values.OfType<string>()];
            }
        }
    }

    /// <summary>Unpairs every remote (their keys stop working) and returns their connection ids.</summary>
    public IReadOnlyList<string> RevokeRemotes(DateTimeOffset now)
    {
        lock (_lock)
        {
            List<string> connections = [.. _remotes.Values.OfType<string>()];
            _remotes.Clear();
            _lastActivityAt = now;
            return connections;
        }
    }

    public Result SetStatus(RemoteStatus status, DateTimeOffset now)
    {
        var validation = status.Validate();
        if (validation.IsFailure)
        {
            return validation;
        }

        lock (_lock)
        {
            _lastStatus = status;
            _lastActivityAt = now;
        }

        return Result.Success();
    }

    public void Touch(DateTimeOffset now)
    {
        lock (_lock)
        {
            _lastActivityAt = now;
        }
    }
}

internal static class RemoteSecrets
{
    /// <summary>256-bit random, URL-safe (43 characters of base64url).</summary>
    public static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public const int Length = 43;

    public static bool LooksValid(string? value) =>
        value is { Length: Length } && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
