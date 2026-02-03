namespace Api.Contracts.Users;

internal sealed class LoginUserRequest
{
    public required string Email { get; set; }
    public required string Password { get; set; }
}