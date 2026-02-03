namespace Api.Contracts.Users;

internal sealed class UpdateUserRequest
{
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
}
