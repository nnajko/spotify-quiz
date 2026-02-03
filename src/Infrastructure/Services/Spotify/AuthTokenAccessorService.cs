namespace Infrastructure.Services.Spotify;

internal sealed class AuthTokenAccessorService
{
    private AuthToken _authToken = new();

    public string AccessToken => _authToken.AccessToken;

    public bool IsExpired => _authToken.IsExpired;

    public void SetAuthToken(AuthToken authToken)
    {
        _authToken = authToken ?? new AuthToken();
    }
}
