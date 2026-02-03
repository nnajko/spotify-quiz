namespace Api.Contracts.Users;

internal sealed class LogoutUserRequest
{
    public required string RefreshToken { get; init; }
}
