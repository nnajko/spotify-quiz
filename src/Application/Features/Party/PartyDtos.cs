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

/// <summary>How many songs the library has for a party, overall and per decade.</summary>
public sealed record PartyDecadesDto
{
    /// <summary>Songs with a preview clip: what an "Alla" party picks from.</summary>
    public required int AllCount { get; init; }

    /// <summary>Decades with enough songs for a party, oldest first.</summary>
    public required IReadOnlyList<PartyDecadeDto> Decades { get; init; }
}

/// <summary>A decade (e.g. 1980 for the 80s) and how many songs with a reliable year it has.</summary>
public sealed record PartyDecadeDto(int Decade, int Count);
