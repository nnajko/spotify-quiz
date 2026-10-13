using Application.Common.Interfaces;

using Infrastructure.Options;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

using SharedKernel;
using SharedKernel.Errors;

namespace Infrastructure.Identity;

/// <summary>
/// Validates Google ID tokens against Google's published signing keys (JWKS from the OpenID
/// discovery document, cached and refreshed by <see cref="ConfigurationManager{T}"/>).
/// </summary>
internal sealed partial class GoogleTokenValidator : IGoogleTokenValidator
{
    private const string DiscoveryUrl = "https://accounts.google.com/.well-known/openid-configuration";
    private const int MaxTokenLength = 4096;
    private static readonly string[] ValidIssuers = ["accounts.google.com", "https://accounts.google.com"];

    private readonly ConfigurationManager<OpenIdConnectConfiguration> _configurationManager = new(
        DiscoveryUrl,
        new OpenIdConnectConfigurationRetriever(),
        new HttpDocumentRetriever { RequireHttps = true });

    private readonly JsonWebTokenHandler _tokenHandler = new();
    private readonly ILogger<GoogleTokenValidator> _logger;

    public GoogleTokenValidator(IOptions<GoogleOptions> options, ILogger<GoogleTokenValidator> logger)
    {
        _logger = logger;
        ClientId = string.IsNullOrWhiteSpace(options.Value.ClientId) ? null : options.Value.ClientId.Trim();
    }

    public bool IsEnabled => ClientId is not null;

    public string? ClientId { get; }

    public async Task<Result<GoogleIdentity>> ValidateAsync(string idToken, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return Result.Failure<GoogleIdentity>(UserErrors.GoogleSignInDisabled);
        }

        if (string.IsNullOrWhiteSpace(idToken) || idToken.Length > MaxTokenLength)
        {
            return Result.Failure<GoogleIdentity>(UserErrors.InvalidGoogleToken);
        }

        var result = await ValidateWithCurrentKeysAsync(idToken, cancellationToken).ConfigureAwait(false);

        // Google rotates signing keys; refresh the cached JWKS once if the key wasn't found.
        if (!result.IsValid && result.Exception is SecurityTokenSignatureKeyNotFoundException)
        {
            _configurationManager.RequestRefresh();
            result = await ValidateWithCurrentKeysAsync(idToken, cancellationToken).ConfigureAwait(false);
        }

        if (!result.IsValid)
        {
            LogValidationFailed(result.Exception?.GetType().Name ?? "unknown");
            return Result.Failure<GoogleIdentity>(UserErrors.InvalidGoogleToken);
        }

        var subject = GetString(result.Claims, "sub");
        var email = GetString(result.Claims, "email");
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(email))
        {
            return Result.Failure<GoogleIdentity>(UserErrors.InvalidGoogleToken);
        }

        return new GoogleIdentity(
            subject,
            email,
            IsTrue(result.Claims, "email_verified"),
            GetString(result.Claims, "given_name"),
            GetString(result.Claims, "family_name"));
    }

    private async Task<TokenValidationResult> ValidateWithCurrentKeysAsync(string idToken, CancellationToken cancellationToken)
    {
        OpenIdConnectConfiguration configuration;
        try
        {
            configuration = await _configurationManager.GetConfigurationAsync(cancellationToken).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Discovery/JWKS fetch failures must surface as a failed sign-in, not a 500
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogDiscoveryFailed(ex.GetType().Name, ex.Message);
            return new TokenValidationResult { IsValid = false, Exception = ex };
        }

        return await _tokenHandler.ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidIssuers = ValidIssuers,
            ValidAudience = ClientId,
            IssuerSigningKeys = configuration.SigningKeys,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromMinutes(2)
        }).ConfigureAwait(false);
    }

    private static string? GetString(IDictionary<string, object> claims, string name) =>
        claims.TryGetValue(name, out var value) ? value?.ToString() : null;

    private static bool IsTrue(IDictionary<string, object> claims, string name) =>
        claims.TryGetValue(name, out var value) && value switch
        {
            bool b => b,
            string s => bool.TryParse(s, out var parsed) && parsed,
            _ => false
        };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google ID token validation failed: {Reason}")]
    private partial void LogValidationFailed(string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to load Google signing keys: {ExceptionType} - {ErrorMessage}")]
    private partial void LogDiscoveryFailed(string exceptionType, string errorMessage);
}
