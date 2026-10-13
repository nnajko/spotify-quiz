using System.Text.RegularExpressions;

namespace Application.Features.Moderation.Text;

/// <summary>
/// A word-list entry: a single word or a phrase, optionally matching any word that starts with it.
/// </summary>
internal sealed record ModerationTermEntry(string Term, string Category);

/// <summary>
/// A piece of quiz text to check, e.g. the title or the answer to question 3.
/// </summary>
internal sealed record ModerationField(string Name, string Text);

/// <summary>
/// A word-list match in quiz text.
/// </summary>
/// <param name="Term">The word-list entry that matched.</param>
/// <param name="Category">profanity, slur, hate or custom.</param>
/// <param name="Field">Which quiz field it was found in.</param>
/// <param name="Snippet">The surrounding text, for the admin.</param>
/// <param name="Matched">The exact text that matched.</param>
/// <param name="InSongMetadata">True when the same word appears in a linked song's title or artist,
/// which usually means it is a legitimate song title rather than something the quiz author wrote.</param>
internal sealed record WordListHit(string Term, string Category, string Field, string Snippet, string Matched, bool InSongMetadata);

/// <summary>
/// Whole-word matcher for moderation word lists. Built once from deny and allow entries and reused.
/// Only whole words (or "starts with" entries marked with a trailing *) match, so innocent words that
/// merely contain a listed word ("Scunthorpe") are never flagged.
/// </summary>
internal sealed partial class WordListMatcher
{
    private const int SnippetContext = 30;

    private static readonly string[] HateSymbols = ["卐", "卍", "ᛋᛋ", "ϟϟ", "ꖦ"];

    private readonly List<TermPattern> _deny;
    private readonly List<TermPattern> _allow;
    private readonly Dictionary<string, List<TermPattern>> _singleExact = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<TermPattern>> _singleCollapsed = new(StringComparer.Ordinal);

    public WordListMatcher(IEnumerable<ModerationTermEntry> deny, IEnumerable<ModerationTermEntry> allow)
    {
        _deny = deny.SelectMany(BuildPatterns).ToList();
        _allow = allow.SelectMany(BuildPatterns).ToList();

        foreach (var pattern in _deny.Where(p => p.Words.Length == 1 && !p.Prefix))
        {
            Add(_singleExact, pattern.Words[0], pattern);

            var collapsed = ModerationTextNormalizer.CollapseRepeats(pattern.Words[0]);
            if (collapsed.Length >= 3)
            {
                Add(_singleCollapsed, collapsed, pattern);
            }
        }
    }

    public int DenyPatternCount => _deny.Count;

    /// <summary>
    /// Finds word-list hits in the given fields. <paramref name="songMetadata"/> is the artists and titles
    /// of the linked songs, used only to annotate hits.
    /// </summary>
    public IReadOnlyList<WordListHit> FindHits(IEnumerable<ModerationField> fields, IEnumerable<string>? songMetadata = null)
    {
        var songWords = new HashSet<string>(StringComparer.Ordinal);
        foreach (var text in songMetadata ?? [])
        {
            foreach (var token in ModerationTextNormalizer.Tokenize(text))
            {
                songWords.UnionWith(token.Forms);
            }
        }

        var hits = new List<WordListHit>();
        foreach (var field in fields)
        {
            hits.AddRange(FindHitsInField(field, songWords));
        }

        return hits;
    }

    private IEnumerable<WordListHit> FindHitsInField(ModerationField field, HashSet<string> songWords)
    {
        if (string.IsNullOrWhiteSpace(field.Text))
        {
            yield break;
        }

        var tokens = ModerationTextNormalizer.Tokenize(field.Text);
        var allowed = FindAllowedTokens(tokens);
        var seen = new HashSet<(string Term, int Start)>();

        for (var i = 0; i < tokens.Count; i++)
        {
            foreach (var (pattern, length) in MatchAt(tokens, i))
            {
                if (Enumerable.Range(i, length).All(allowed.Contains))
                {
                    continue;
                }

                var start = tokens[i].Start;
                var end = tokens[i + length - 1].End;
                if (!seen.Add((pattern.Display, start)))
                {
                    continue;
                }

                var inSong = Enumerable.Range(i, length).All(k => tokens[k].Forms.Any(songWords.Contains));
                yield return new WordListHit(
                    pattern.Display,
                    pattern.Category,
                    field.Name,
                    Snippet(field.Text, start, end),
                    field.Text[start..end],
                    inSong);
            }
        }

        foreach (var hit in FindSymbolHits(field))
        {
            yield return hit;
        }
    }

    private IEnumerable<(TermPattern Pattern, int Length)> MatchAt(IReadOnlyList<ModerationToken> tokens, int index)
    {
        var token = tokens[index];

        // Fast path: single exact words.
        foreach (var form in token.Forms)
        {
            if (_singleExact.TryGetValue(form, out var exact))
            {
                foreach (var pattern in exact)
                {
                    yield return (pattern, 1);
                }
            }
        }

        // Stretched words ("fuuuuck", "shiiit") only when the word actually contains repeats,
        // so "as" never matches an entry like "ass".
        if (token.HasRepeatedLetters)
        {
            foreach (var form in token.Forms)
            {
                if (_singleCollapsed.TryGetValue(ModerationTextNormalizer.CollapseRepeats(form), out var collapsed))
                {
                    foreach (var pattern in collapsed)
                    {
                        yield return (pattern, 1);
                    }
                }
            }
        }

        // Masked words ("f*ck", "sh*t", "f**king").
        if (token.HasWildcard)
        {
            foreach (var pattern in _deny.Where(p => p.Words.Length == 1))
            {
                var word = pattern.Words[0];
                var matches = token.Forms.Any(f => pattern.Prefix
                    ? f.Length >= word.Length && WildcardEquals(f[..word.Length], word)
                    : WildcardEquals(f, word));

                if (matches)
                {
                    yield return (pattern, 1);
                }
            }
        }

        // Prefix entries and phrases.
        foreach (var pattern in _deny.Where(p => p.Prefix || p.Words.Length > 1))
        {
            if (MatchesSequence(tokens, index, pattern))
            {
                yield return (pattern, pattern.Words.Length);
            }
        }
    }

    private HashSet<int> FindAllowedTokens(IReadOnlyList<ModerationToken> tokens)
    {
        var allowed = new HashSet<int>();
        for (var i = 0; i < tokens.Count; i++)
        {
            foreach (var pattern in _allow)
            {
                if (MatchesSequence(tokens, i, pattern))
                {
                    for (var k = 0; k < pattern.Words.Length; k++)
                    {
                        allowed.Add(i + k);
                    }
                }
            }
        }

        return allowed;
    }

    private static bool MatchesSequence(IReadOnlyList<ModerationToken> tokens, int index, TermPattern pattern)
    {
        if (index + pattern.Words.Length > tokens.Count)
        {
            return false;
        }

        for (var k = 0; k < pattern.Words.Length; k++)
        {
            var isLast = k == pattern.Words.Length - 1;
            var word = pattern.Words[k];
            var token = tokens[index + k];

            var matches = token.Forms.Any(f =>
                f == word
                || (isLast && pattern.Prefix && f.StartsWith(word, StringComparison.Ordinal)));

            // Stretched spellings ("fuuuucking") of entries with at least three distinct letters.
            if (!matches && token.HasRepeatedLetters)
            {
                var collapsedWord = ModerationTextNormalizer.CollapseRepeats(word);
                matches = collapsedWord.Length >= 3 && token.Forms
                    .Select(ModerationTextNormalizer.CollapseRepeats)
                    .Any(f => f == collapsedWord || (isLast && pattern.Prefix && f.StartsWith(collapsedWord, StringComparison.Ordinal)));
            }

            if (!matches)
            {
                return false;
            }
        }

        return true;
    }

    private static bool WildcardEquals(string masked, string word)
    {
        if (masked.Length != word.Length || masked.Length < 3)
        {
            return false;
        }

        var visible = 0;
        for (var i = 0; i < masked.Length; i++)
        {
            if (masked[i] == ModerationTextNormalizer.Wildcard)
            {
                continue;
            }

            if (masked[i] != word[i])
            {
                return false;
            }

            visible++;
        }

        // "***" or "s**" is too vague to call.
        return visible >= 2;
    }

    private static IEnumerable<WordListHit> FindSymbolHits(ModerationField field)
    {
        foreach (var symbol in HateSymbols)
        {
            var index = field.Text.IndexOf(symbol, StringComparison.Ordinal);
            if (index >= 0)
            {
                yield return new WordListHit(symbol, "hate", field.Name, Snippet(field.Text, index, index + symbol.Length), symbol, false);
            }
        }

        foreach (Match match in EchoPattern().Matches(field.Text))
        {
            yield return new WordListHit("(((echo)))", "hate", field.Name, Snippet(field.Text, match.Index, match.Index + match.Length), match.Value, false);
        }
    }

    private static string Snippet(string text, int start, int end)
    {
        var from = Math.Max(0, start - SnippetContext);
        var to = Math.Min(text.Length, end + SnippetContext);
        var prefix = from > 0 ? "…" : string.Empty;
        var suffix = to < text.Length ? "…" : string.Empty;
        return $"{prefix}{text[from..to]}{suffix}";
    }

    private static IEnumerable<TermPattern> BuildPatterns(ModerationTermEntry entry)
    {
        var term = entry.Term.Trim();
        var prefix = term.EndsWith(ModerationTextNormalizer.Wildcard);
        if (prefix)
        {
            term = term.TrimEnd(ModerationTextNormalizer.Wildcard);
        }

        var words = term
            .Split([' ', '\t', '-', '_', '/', '.'], StringSplitOptions.RemoveEmptyEntries)
            .Select(ModerationTextNormalizer.NormalizeTermWord)
            .Where(w => w.Length > 0)
            .ToArray();

        if (words.Length == 0 || (prefix && words[^1].Length < 3))
        {
            yield break;
        }

        yield return new TermPattern(entry.Term.Trim(), entry.Category, words, prefix);

        // Phrases are also matched written together ("siegheil", "whitepower").
        if (words.Length > 1)
        {
            var joined = ModerationTextNormalizer.NormalizeTermWord(string.Concat(term.Split([' ', '\t', '-', '_', '/', '.'], StringSplitOptions.RemoveEmptyEntries)));
            if (joined.Length >= 4)
            {
                yield return new TermPattern(entry.Term.Trim(), entry.Category, [joined], prefix);
            }
        }
    }

    private static void Add(Dictionary<string, List<TermPattern>> map, string key, TermPattern pattern)
    {
        if (!map.TryGetValue(key, out var list))
        {
            list = [];
            map[key] = list;
        }

        list.Add(pattern);
    }

    [GeneratedRegex(@"\(\(\(\s*[^()]{1,60}?\s*\)\)\)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex EchoPattern();

    private sealed record TermPattern(string Display, string Category, string[] Words, bool Prefix);
}
