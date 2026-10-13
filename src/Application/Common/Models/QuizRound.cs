namespace Application.Common.Models;

/// <summary>
/// A round (section) the generated quiz must contain, e.g. one per playlist when a quiz is
/// built from several playlists. When rounds are given, the generated questions are grouped
/// into exactly these sections in this order, instead of the AI's own grouping.
/// </summary>
public sealed record QuizRound(string Title, IReadOnlyList<Guid> SongIds);
