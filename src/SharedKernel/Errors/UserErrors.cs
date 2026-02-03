namespace SharedKernel.Errors;

public static class UserErrors
{
    public static readonly ApplicationError NotFound = new("User.NotFound", "User with the given id does not exist.");
    public static readonly ApplicationError AlreadyExists = new("User.AlreadyExists", "A user with this email already exists.");
    public static readonly ApplicationError InvalidCredentials = new("User.InvalidCredentials", "The provided email or password is incorrect.");
    public static readonly ApplicationError TokenExpired = new("User.TokenExpired", "The refresh token has expired.");
    public static readonly ApplicationError InvalidCurrentPassword = new("User.InvalidCurrentPassword", "The current password is incorrect.");
}