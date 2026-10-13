namespace Application.Common;

/// <summary>
/// Emails are compared case-insensitively. New addresses are stored normalized; lookups compare
/// against <c>Email.ToLower()</c> so rows created before normalization still match.
/// </summary>
public static class EmailNormalizer
{
#pragma warning disable CA1308 // Lowercase is the canonical form for stored email addresses
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();
#pragma warning restore CA1308
}
