namespace Application.Common.Constants;

public static class LegalConstants
{
    /// <summary>
    /// Version (date) of the terms a buyer accepts at checkout. Bump it whenever the terms change,
    /// so each recorded consent can be matched to the text that was shown.
    /// </summary>
    public const string TermsVersion = "2026-10-16";
}
