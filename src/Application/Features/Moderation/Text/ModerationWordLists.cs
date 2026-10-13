using System.Reflection;

namespace Application.Features.Moderation.Text;

/// <summary>
/// The built-in word lists shipped as embedded resources (Features/Moderation/WordLists/*.txt).
/// </summary>
internal static class ModerationWordLists
{
    private const string ResourcePrefix = "Moderation.WordLists.";

    private static readonly Lazy<IReadOnlyList<ModerationTermEntry>> DenyLazy = new(() =>
    [
        .. Load("profanity-en.txt", "profanity"),
        .. Load("profanity-sv.txt", "profanity"),
        .. Load("slurs-en.txt", "slur"),
        .. Load("slurs-sv.txt", "slur"),
        .. Load("hate.txt", "hate")
    ]);

    private static readonly Lazy<IReadOnlyList<ModerationTermEntry>> AllowLazy = new(() => Load("allow.txt", "allow"));

    public static IReadOnlyList<ModerationTermEntry> Deny => DenyLazy.Value;

    public static IReadOnlyList<ModerationTermEntry> Allow => AllowLazy.Value;

    private static List<ModerationTermEntry> Load(string fileName, string category)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourcePrefix + fileName)
            ?? throw new InvalidOperationException($"Moderation word list '{fileName}' is not embedded.");
        using var reader = new StreamReader(stream);

        var entries = new List<ModerationTermEntry>();
        while (reader.ReadLine() is { } line)
        {
            var term = line.Trim();
            if (term.Length > 0 && !term.StartsWith('#'))
            {
                entries.Add(new ModerationTermEntry(term, category));
            }
        }

        return entries;
    }
}
