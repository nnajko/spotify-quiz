namespace Domain.Common;

/// <summary>
/// A seasonal theme (e.g. julquiz). The public pages, copy and active windows live in the
/// frontend; the backend only needs the slug for validation and the theme hint for the AI.
/// </summary>
/// <param name="Slug">URL slug, also used as the season key in the database.</param>
/// <param name="Name">Swedish display name, used in the prompt.</param>
/// <param name="PromptTheme">Swedish instruction for how the quiz should lean into the season.</param>
public sealed record Season(string Slug, string Name, string PromptTheme);

/// <summary>The fixed list of seasons. Add a season here and in the frontend's seasons.ts.</summary>
public static class SeasonCatalog
{
    /// <summary>Max length of a season slug column.</summary>
    public const int SlugMaxLength = 64;

    public static IReadOnlyList<Season> All { get; } =
    [
        new("julquiz", "Julquiz",
            "Quizet spelas i juletid – på julbordet, julfesten eller med familjen i jul. Ge titeln, beskrivningen och sektionstitlarna en tydlig julkänsla (snö, glögg, tomtar, julklappar, Kalle Anka, julbord) och vinkla gärna frågorna mot jul, vinter och högtidsminnen när det finns en sann koppling."),
        new("nyarsquiz", "Nyårsquiz",
            "Quizet spelas på nyårsafton eller en nyårsfest. Ge titeln, beskrivningen och sektionstitlarna en festlig nyårskänsla (fyrverkerier, nedräkning, champagne, året som gått, nyårslöften) och vinkla gärna frågorna mot fest, tillbakablickar och milstolpar när det finns en sann koppling."),
        new("melodifestivalen-quiz", "Melodifestivalen-quiz",
            "Quizet spelas under Melodifestivalens säsong, ofta på en mellofest framför TV:n. Ge titeln, beskrivningen och sektionstitlarna en schlager- och mellokänsla (deltävlingar, Andra chansen, poäng, glitter, vindmaskiner) och vinkla gärna frågorna mot Melodifestivalen, Eurovision, placeringar och tävlingsår när det finns en sann koppling."),
        new("midsommarquiz", "Midsommarquiz",
            "Quizet spelas på midsommar, ofta utomhus med vänner och familj. Ge titeln, beskrivningen och sektionstitlarna en svensk sommar- och midsommarkänsla (midsommarstång, sill, jordgubbar, blomsterkransar, ljusa nätter, allsång) och vinkla gärna frågorna mot sommar, Sverige och allsång när det finns en sann koppling."),
        new("studentquiz", "Studentquiz",
            "Quizet spelas kring studenten och skolavslutningen – på studentfesten, flaket eller mottagningen. Ge titeln, beskrivningen och sektionstitlarna en studentkänsla (studentmössa, flak, utspring, skolåren, sommarlov) och vinkla gärna frågorna mot ungdom, skoltiden och festlåtar när det finns en sann koppling.")
    ];

    public static Season? Find(string? slug) =>
        string.IsNullOrWhiteSpace(slug)
            ? null
            : All.FirstOrDefault(s => string.Equals(s.Slug, slug.Trim(), StringComparison.OrdinalIgnoreCase));

    public static bool IsKnown(string? slug) => Find(slug) is not null;
}
