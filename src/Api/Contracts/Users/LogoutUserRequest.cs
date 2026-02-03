namespace Api.Contracts.Users;

public sealed class LogoutUserRequest
{
    public required string RefreshToken { get; init; }
}
