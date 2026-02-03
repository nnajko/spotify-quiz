using Domain.Common;

namespace Domain.Entities;

public class User : BaseEntity
{
    public required string Email { get; init; }
    public required string PasswordHash { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
}