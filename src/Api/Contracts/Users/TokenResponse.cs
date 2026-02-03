namespace Api.Contracts.Users;

internal sealed class TokenResponse
{
    public required string AccessToken { get; init; }
    public required string RefreshToken { get; init; }
}
