using SharedKernel;

namespace Application.Common.Interfaces;

/// <summary>
/// Validates Google Identity Services ID tokens (signature, issuer, audience, expiry).
/// </summary>
public interface IGoogleTokenValidator
{
    /// <summary>Whether Google sign-in is configured.</summary>
    bool IsEnabled { get; }

    /// <summary>The configured OAuth client ID, or null when disabled. Not a secret.</summary>
    string? ClientId { get; }

    Task<Result<GoogleIdentity>> ValidateAsync(string idToken, CancellationToken cancellationToken = default);
}

/// <summary>Claims taken from a validated Google ID token.</summary>
public sealed record GoogleIdentity(
    string Subject,
    string Email,
    bool EmailVerified,
    string? GivenName,
    string? FamilyName);
