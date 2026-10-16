namespace Application.Features.Party;

/// <summary>A music quiz prepared for solo party play: four options per song, which one is right.</summary>
public sealed record PartyRoundDto
{
    public required Guid QuizId { get; init; }
    public required string Title { get; init; }
    public required IReadOnlyList<PartyRoundQuestionDto> Questions { get; init; }
}

public sealed record PartyRoundQuestionDto
{
    public required Guid QuestionId { get; init; }
    public required string SectionTitle { get; init; }
    public required int SectionIndex { get; init; }

    /// <summary>"Title" (which song?) or "Artist" (which artist?).</summary>
    public required string Prompt { get; init; }
    public required IReadOnlyList<string> Options { get; init; }
    public required int CorrectIndex { get; init; }
    public required string SongTitle { get; init; }
    public required string Artist { get; init; }
    public string? PreviewUrl { get; init; }

    /// <summary>Spotify track id, for "Öppna i Spotify" after answering.</summary>
    public string? SpotifyId { get; init; }
}

public sealed record CreatedPartyDto
{
    public required Guid QuizId { get; init; }
    public required int SongCount { get; init; }

    /// <summary>True when an earlier party from the same playlist was reused instead of a new one.</summary>
    public required bool Reused { get; init; }
}
