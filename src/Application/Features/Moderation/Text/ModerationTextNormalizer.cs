using System.Globalization;
using System.Text;

namespace Application.Features.Moderation.Text;

/// <summary>
/// A word in a piece of text, with its position in the original string and its normalized forms.
/// </summary>
/// <param name="HasRepeatedLetters">The word is deliberately stretched ("fuuuck"): 3+ identical letters in a row.</param>
internal sealed record ModerationToken(int Start, int End, IReadOnlyList<string> Forms, bool HasRepeatedLetters, bool HasWildcard);

/// <summary>
/// Turns text into normalized words so obfuscated spellings ("F*ck", "sh1t", "n.a.z.i", "fuuuuck",
/// Cyrillic look-alikes) compare equal to the word-list entries.
/// </summary>
internal static class ModerationTextNormalizer
{
    public const char Wildcard = '*';

    // Swedish letters that change meaning (hora vs höra) and must survive accent stripping.
    private const string KeptLetters = "åäöæø";

    private static readonly Dictionary<char, char> Homoglyphs = new()
    {
        // Cyrillic
        ['а'] = 'a', ['в'] = 'b', ['е'] = 'e', ['к'] = 'k', ['м'] = 'm', ['н'] = 'h', ['о'] = 'o',
        ['р'] = 'p', ['с'] = 'c', ['т'] = 't', ['у'] = 'y', ['х'] = 'x', ['і'] = 'i', ['ѕ'] = 's',
        ['ј'] = 'j', ['ԁ'] = 'd', ['ɡ'] = 'g',
        // Greek
        ['α'] = 'a', ['β'] = 'b', ['ε'] = 'e', ['ι'] = 'i', ['κ'] = 'k', ['ν'] = 'v', ['ο'] = 'o',
        ['ρ'] = 'p', ['τ'] = 't', ['υ'] = 'u', ['χ'] = 'x'
    };

    private static readonly Dictionary<char, char> Leet = new()
    {
        ['0'] = 'o', ['1'] = 'i', ['3'] = 'e', ['4'] = 'a', ['5'] = 's', ['7'] = 't',
        ['@'] = 'a', ['$'] = 's', ['!'] = 'i'
    };

    /// <summary>
    /// Normalizes a single character: lowercase, look-alike letters to Latin, accents removed
    /// (except Swedish å/ä/ö and æ/ø). Returns an empty string for combining marks.
    /// </summary>
    public static string NormalizeChar(char c)
    {
        var lower = char.ToLowerInvariant(c);

        if (Homoglyphs.TryGetValue(lower, out var latin))
        {
            return latin.ToString();
        }

        if (KeptLetters.Contains(lower, StringComparison.Ordinal))
        {
            return lower.ToString();
        }

        var decomposed = lower.ToString().Normalize(NormalizationForm.FormKD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var d in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(d) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(d));
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Splits text into words and normalizes each one. Single letters separated by spaces or
    /// punctuation ("f u c k", "n.a.z.i") are also joined into an extra word.
    /// </summary>
    public static IReadOnlyList<ModerationToken> Tokenize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var raw = SplitRawTokens(text);
        var tokens = new List<ModerationToken>(raw.Count);
        foreach (var (start, end) in raw)
        {
            var token = NormalizeToken(text, start, end);
            if (token is not null)
            {
                tokens.Add(token);
            }
        }

        return AddJoinedSingleLetters(text, tokens);
    }

    /// <summary>
    /// Normalizes a word-list entry word the same way as text, so both sides compare equal.
    /// </summary>
    public static string NormalizeTermWord(string word)
    {
        var token = NormalizeToken(word, 0, word.Length);
        return token?.Forms[0] ?? string.Empty;
    }

    /// <summary>
    /// Collapses runs of the same letter ("fuuuck" → "fuck", "ass" → "as").
    /// </summary>
    public static string CollapseRepeats(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (builder.Length == 0 || builder[^1] != c)
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static bool IsTokenChar(char c) =>
        char.IsLetterOrDigit(c)
        || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
        || c is Wildcard or '@' or '$' or '!';

    private static List<(int Start, int End)> SplitRawTokens(string text)
    {
        var result = new List<(int, int)>();
        var i = 0;
        while (i < text.Length)
        {
            while (i < text.Length && !IsTokenChar(text[i]))
            {
                i++;
            }

            var start = i;
            while (i < text.Length && IsTokenChar(text[i]))
            {
                i++;
            }

            // '!' and '*' at the edges are punctuation ("fuck!", "*note*"), not part of the word.
            var end = i;
            while (start < end && text[start] is '!' or Wildcard)
            {
                start++;
            }

            while (end > start && text[end - 1] is '!' or Wildcard)
            {
                end--;
            }

            if (end > start)
            {
                result.Add((start, end));
            }
        }

        return result;
    }

    private static ModerationToken? NormalizeToken(string text, int start, int end)
    {
        var builder = new StringBuilder(end - start);
        for (var i = start; i < end; i++)
        {
            builder.Append(NormalizeChar(text[i]));
        }

        var normalized = builder.ToString();
        if (normalized.Length == 0)
        {
            return null;
        }

        var hasLetter = normalized.Any(char.IsLetter);
        if (!hasLetter)
        {
            // Pure numbers and symbols ("1488", "$100") are kept as-is; leetspeak only applies inside words.
            var digitsOnly = new string(normalized.Where(char.IsLetterOrDigit).ToArray());
            return digitsOnly.Length == 0
                ? null
                : new ModerationToken(start, end, [digitsOnly], false, false);
        }

        var forms = new List<string> { ApplyLeet(normalized, oneAs: 'i') };
        if (normalized.Contains('1', StringComparison.Ordinal))
        {
            forms.Add(ApplyLeet(normalized, oneAs: 'l'));
        }

        var primary = forms[0];
        var hasRepeats = HasStretchedLetters(primary);
        var hasWildcard = primary.Contains(Wildcard, StringComparison.Ordinal);

        return new ModerationToken(start, end, forms, hasRepeats, hasWildcard);
    }

    private static string ApplyLeet(string value, char oneAs)
    {
        var chars = value.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] == '1')
            {
                chars[i] = oneAs;
            }
            else if (Leet.TryGetValue(chars[i], out var letter))
            {
                chars[i] = letter;
            }
        }

        return new string(chars);
    }

    private static List<ModerationToken> AddJoinedSingleLetters(string text, List<ModerationToken> tokens)
    {
        var result = new List<ModerationToken>(tokens);
        var i = 0;
        while (i < tokens.Count)
        {
            var j = i;
            while (j < tokens.Count
                   && IsSingleLetter(tokens[j])
                   && (j == i || IsShortSeparator(text, tokens[j - 1].End, tokens[j].Start)))
            {
                j++;
            }

            if (j - i >= 3)
            {
                var joined = string.Concat(tokens.Skip(i).Take(j - i).Select(t => t.Forms[0]));
                var hasRepeats = HasStretchedLetters(joined);
                result.Add(new ModerationToken(tokens[i].Start, tokens[j - 1].End, [joined], hasRepeats, false));
            }

            i = Math.Max(j, i + 1);
        }

        return result;
    }

    /// <summary>
    /// True for deliberately stretched words ("fuuuck"): three or more of the same letter in a row.
    /// Ordinary double letters ("horror", "kiss") don't count, or "horror" would collapse to a listed word.
    /// </summary>
    private static bool HasStretchedLetters(string value)
    {
        for (var i = 2; i < value.Length; i++)
        {
            if (char.IsLetter(value[i]) && value[i] == value[i - 1] && value[i] == value[i - 2])
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSingleLetter(ModerationToken token) =>
        token.Forms[0].Length == 1 && char.IsLetter(token.Forms[0][0]);

    private static bool IsShortSeparator(string text, int from, int to) =>
        to - from is >= 1 and <= 2 && text[from..to].All(c => !char.IsLetterOrDigit(c));
}
