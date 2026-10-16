using System.Collections.ObjectModel;

using Domain.Entities;
using Domain.Enums;

namespace Application.Features.Party;

/// <summary>
/// Shared rules for parties: a party is stored as a private "party-only" quiz owned by the user, so
/// the existing host flow, replays and share links work unchanged. Free, but limited per user.
/// </summary>
internal static class PartyQuiz
{
    /// <summary>Rate-limit key shared by playlist and library parties.</summary>
    internal const string RateLimitKey = "party-create";
    internal const int MaxPartiesPerWindow = 10;
    internal const int RateLimitWindowMinutes = 60;
    internal const int MaxTitleLength = 100;

    internal static Quiz Create(Guid ownerId, string title, IReadOnlyList<Song> songs, string? sourcePlaylistId, DateTimeOffset created) => new()
    {
        Title = title.Length > MaxTitleLength ? title[..MaxTitleLength] : title,
        Description = string.Empty,
        DecisiveQuestion = string.Empty,
        DecisiveAnswer = string.Empty,
        OwnerId = ownerId,
        Kind = QuizKind.Music,
        IsPartyOnly = true,
        SourcePlaylistIds = sourcePlaylistId,
        Sections = BuildSections(songs),
        // Set here too (the auditing interceptor also does) so the playlist reuse window is exact.
        Created = created
    };

    /// <summary>
    /// Two rounds when there are enough songs, so the double-points final has something to
    /// double: the last third is the final. Questions only hold the song; party mode needs no
    /// written question or answer.
    /// </summary>
    internal static Collection<Section> BuildSections(IReadOnlyList<Song> songs)
    {
        var finalCount = songs.Count >= 10 ? songs.Count / 3 : 0;
        var warmUp = songs.Take(songs.Count - finalCount).ToList();
        var final = songs.Skip(songs.Count - finalCount).ToList();

        var sections = new Collection<Section> { CreateSection(finalCount > 0 ? "Uppvärmning" : "Party", 0, warmUp) };
        if (final.Count > 0)
        {
            sections.Add(CreateSection("Final", 1, final));
        }

        return sections;
    }

    private static Section CreateSection(string title, int order, IReadOnlyList<Song> songs) => new()
    {
        Title = title,
        Description = string.Empty,
        Order = order,
        Questions = new Collection<Question>([.. songs.Select((song, index) => new Question
        {
            SongId = song.Id,
            SongQuestion = string.Empty,
            SongAnswer = string.Empty,
            Order = index
        })])
    };
}
