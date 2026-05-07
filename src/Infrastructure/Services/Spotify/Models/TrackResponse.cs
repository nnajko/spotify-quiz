using System.Globalization;
using System.Text.Json.Serialization;

namespace Infrastructure.Services.Spotify.Models;

internal sealed class TrackResponse
{
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("duration_ms")]
    public required int DurationMs { get; init; }

    [JsonPropertyName("artists")]
    public required ArtistResponse[] Artists { get; init; }

    [JsonPropertyName("album")]
    public required AlbumResponse Album { get; init; }

    [JsonPropertyName("external_ids")]
    public ExternalIdsResponse? ExternalIds { get; init; }

    [JsonPropertyName("preview_url")]
    public string? PreviewUrl { get; init; }
}

internal sealed class TracksResponse
{
    [JsonPropertyName("tracks")]
    public required TrackResponse[] Tracks { get; init; }
}

internal sealed class ExternalIdsResponse
{
    [JsonPropertyName("isrc")]
    public string? Isrc { get; init; }
}

internal sealed class PlaylistTracksResponse
{
    [JsonPropertyName("items")]
    public PlaylistItem[]? Items { get; init; }

    [JsonPropertyName("next")]
    public string? Next { get; init; }
}

internal sealed class PlaylistItem
{
    [JsonPropertyName("track")]
    public PlaylistTrack? Track { get; init; }
}

// Track shape inside a playlist item. Differs from TrackResponse only in that
// every field is optional — playlist items can contain local files / removed tracks.
internal sealed class PlaylistTrack
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("duration_ms")]
    public int? DurationMs { get; init; }

    [JsonPropertyName("artists")]
    public ArtistResponse[]? Artists { get; init; }

    [JsonPropertyName("album")]
    public AlbumResponse? Album { get; init; }

    [JsonPropertyName("external_ids")]
    public ExternalIdsResponse? ExternalIds { get; init; }

    [JsonPropertyName("preview_url")]
    public string? PreviewUrl { get; init; }
}

internal sealed class ArtistResponse
{
    [JsonPropertyName("name")]
    public required string Name { get; init; }
}

internal sealed class AlbumResponse
{
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("release_date")]
    public required string ReleaseDate { get; init; }

    [JsonPropertyName("release_date_precision")]
    public required string ReleaseDatePrecision { get; init; }

    [JsonIgnore]
    public int GetReleaseDate
    {
        get
        {
            return int.Parse(this.ReleaseDatePrecision.Equals("day", StringComparison.OrdinalIgnoreCase)
                ? this.ReleaseDate.Split("-").First()
                : this.ReleaseDate, CultureInfo.InvariantCulture);
        }
    }
}