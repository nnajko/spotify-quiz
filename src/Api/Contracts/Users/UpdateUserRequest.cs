namespace Api.Contracts.Users;

public sealed class UpdateUserRequest
{
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
}
