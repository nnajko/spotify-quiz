using System.Globalization;
using System.Text;

using Application.Features.Moderation.Text;

namespace Application.Features.LiveGames;

/// <summary>
/// Nicknames are shown on the TV to everyone in the room, so they're checked against the built-in
/// slur and hate lists (not the admin's custom terms: that would need a database read per join) and may not
/// contain control or invisible formatting characters (zero-width, bidi overrides).
/// </summary>
internal static class NicknameRules
{
    private const int ZeroWidthJoiner = 0x200D;

    // Slurs and hate terms only: mild profanity is common in party nicknames and the host can kick.
    private static readonly Lazy<WordListMatcher> Matcher = new(() =>
        new WordListMatcher(
            ModerationWordLists.Deny.Where(t => t.Category is "slur" or "hate"),
            ModerationWordLists.Allow));

    public static bool IsAllowed(string nickname)
    {
        foreach (var rune in nickname.EnumerateRunes())
        {
            // The zero-width joiner builds emoji sequences (family, flags) and is harmless.
            if (rune.Value == ZeroWidthJoiner)
            {
                continue;
            }

            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format
                or UnicodeCategory.Surrogate or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned)
            {
                return false;
            }
        }

        return Matcher.Value.FindHits([new ModerationField("nickname", nickname)]).Count == 0;
    }
}
