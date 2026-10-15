namespace SharedKernel.Errors;

public static class UserErrors
{
    public static readonly ApplicationError NotFound = new("User.NotFound", "User with the given id does not exist.");
    public static readonly ApplicationError AlreadyExists = new("User.AlreadyExists", "A user with this email already exists.");
    public static readonly ApplicationError InvalidCredentials = new("User.InvalidCredentials", "The provided email or password is incorrect.");
    public static readonly ApplicationError TokenExpired = new("User.TokenExpired", "The refresh token has expired.");
    public static readonly ApplicationError InvalidCurrentPassword = new("User.InvalidCurrentPassword", "The current password is incorrect.");
    public static readonly ApplicationError Unauthorized = new("User.Unauthorized", "You must be logged in to perform this action.");
    public static readonly ApplicationError NotAuthorized = new("User.NotAuthorized", "You are not authorized to perform this action on this user.");
    public static readonly ApplicationError RegistrationRateLimited = new("User.RegistrationRateLimited", "Too many registration attempts. Please try again later.");
    public static readonly ApplicationError InvalidResetToken = new("User.InvalidResetToken", "The password reset token is invalid or has expired.");
    public static readonly ApplicationError ResetTokenExpired = new("User.ResetTokenExpired", "The password reset token has expired. Please request a new one.");
    public static readonly ApplicationError LoginRateLimited = new("User.LoginRateLimited", "Too many failed login attempts. Please try again later.");
    public static readonly ApplicationError PasswordResetRateLimited = new("User.PasswordResetRateLimited", "Too many password reset attempts. Please try again later.");
    public static readonly ApplicationError EmailNotVerified = new("User.EmailNotVerified", "Please verify your email address before logging in.");
    public static readonly ApplicationError AlreadyVerified = new("User.AlreadyVerified", "This email address has already been verified.");
    public static readonly ApplicationError InvalidVerificationToken = new("User.InvalidVerificationToken", "The verification link is invalid or has expired.");
    public static readonly ApplicationError VerificationRateLimited = new("User.VerificationRateLimited", "Too many verification email requests. Please try again later.");
    public static readonly ApplicationError InvalidUsername = new("User.InvalidUsername", "Username must be 3-30 characters: lowercase letters, digits, and hyphens only.");
    public static readonly ApplicationError GoogleSignInDisabled = new("User.GoogleSignInDisabled", "Google sign-in is not enabled.");
    public static readonly ApplicationError InvalidGoogleToken = new("User.InvalidGoogleToken", "Google sign-in failed. Please try again.");
    public static readonly ApplicationError GoogleEmailNotVerified = new("User.GoogleEmailNotVerified", "Your Google account's email address is not verified.");
    public static readonly ApplicationError GoogleAccountConflict = new("User.GoogleAccountConflict", "This account is already linked to a different Google account.");
    public static readonly ApplicationError UsernameTaken = new("User.UsernameTaken", "That username is already taken.");
    public static readonly ApplicationError InvalidSort = new("User.InvalidSort", "Unknown sort column.");
}