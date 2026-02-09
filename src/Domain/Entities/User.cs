using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

public class User : BaseEntity
{
    public required string Email { get; init; }
    public required string PasswordHash { get; set; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }

    /// <summary>
    /// The role of the user in the system.
    /// </summary>
    public UserRole Role { get; init; } = UserRole.User;
}