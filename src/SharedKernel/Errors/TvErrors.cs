namespace SharedKernel.Errors;

public static class TvErrors
{
    public static readonly ApplicationError CodeNotFound = new(
        "Tv.CodeNotFound",
        "No TV is showing this code.");

    public static readonly ApplicationError CodeExpired = new(
        "Tv.CodeExpired",
        "This TV code has expired. The TV shows a new one.");

    public static readonly ApplicationError CodeUsed = new(
        "Tv.CodeUsed",
        "This TV code has already been used.");

    public static readonly ApplicationError ScreenNotFound = new(
        "Tv.ScreenNotFound",
        "The TV screen session has ended.");

    public static readonly ApplicationError NotScreen = new(
        "Tv.NotScreen",
        "This connection is not a TV screen.");

    public static readonly ApplicationError RateLimited = new(
        "Tv.RateLimited",
        "Too many attempts. Please wait a while and try again.");
}
