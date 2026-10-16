namespace Application.Common.MultipleChoice;

/// <summary>Four answer options in display order, and which one is correct.</summary>
public sealed record MultipleChoiceQuestion(IReadOnlyList<string> Options, int CorrectIndex)
{
    public string CorrectOption => Options[CorrectIndex];
}

/// <summary>
/// Shared rules for multiple-choice questions (party mode and trivia): always four options, in an
/// order that is fixed per question so the TV and every phone show the same A/B/C/D.
/// </summary>
public static class MultipleChoiceRules
{
    public const int OptionCount = 4;
    public const int WrongOptionCount = OptionCount - 1;

    /// <summary>
    /// Puts the correct answer and three wrong ones in a shuffled order that only depends on the
    /// question id: the same question always gets the same order, different questions differ.
    /// </summary>
    public static MultipleChoiceQuestion Arrange(Guid questionId, string correct, IReadOnlyList<string> wrong)
    {
        ArgumentNullException.ThrowIfNull(correct);
        ArgumentNullException.ThrowIfNull(wrong);
        if (wrong.Count != WrongOptionCount)
        {
            throw new ArgumentException($"Exactly {WrongOptionCount} wrong options are needed.", nameof(wrong));
        }

        // Track the correct one by position, not by text, so equal texts can't confuse the index.
        var options = new List<(string Text, bool Correct)>(OptionCount) { (correct, true) };
        options.AddRange(wrong.Select(w => (w, false)));

        // Fisher–Yates driven by a tiny xorshift generator seeded from the id. Not security
        // relevant – it only has to be repeatable – and unlike System.Random its sequence is ours.
        var state = (uint)StableHash.Of(questionId) | 1u;
        for (var i = options.Count - 1; i > 0; i--)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            var j = (int)(state % (uint)(i + 1));
            (options[i], options[j]) = (options[j], options[i]);
        }

        return new MultipleChoiceQuestion([.. options.Select(o => o.Text)], options.FindIndex(o => o.Correct));
    }

    /// <summary>Whether <paramref name="choice"/> is a valid option index.</summary>
    public static bool IsValidChoice(int? choice) => choice is >= 0 and < OptionCount;
}

/// <summary>Small deterministic hashes (unlike <see cref="string.GetHashCode()"/>, stable across processes).</summary>
internal static class StableHash
{
    private const uint FnvOffset = 2166136261;
    private const uint FnvPrime = 16777619;

    public static int Of(Guid id) => (int)Fnv(id.ToByteArray(), FnvOffset);

    public static int Of(Guid id, string text)
    {
        var hash = Fnv(id.ToByteArray(), FnvOffset);
        foreach (var c in text)
        {
            hash = (hash ^ c) * FnvPrime;
        }

        return (int)hash;
    }

    private static uint Fnv(byte[] bytes, uint hash)
    {
        foreach (var b in bytes)
        {
            hash = (hash ^ b) * FnvPrime;
        }

        return hash;
    }
}
