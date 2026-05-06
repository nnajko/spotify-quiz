namespace SharedKernel.Errors;

public static class BannerErrors
{
    public static readonly ApplicationError NotFound = new("Banner.NotFound", "Banner not found.");
    public static readonly ApplicationError TextRequired = new("Banner.TextRequired", "Banner text is required.");
}
