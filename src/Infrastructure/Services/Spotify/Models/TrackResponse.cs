using System.Globalization;
using System.Text.Json.Serialization;

namespace Infrastructure.Services.Spotify.Models;

internal sealed class TrackResponse
{
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("duration_ms")]
    public required int DurationMs { get; init; }

    [JsonPropertyName("artists")]
    public required ArtistResponse[] Artists { get; init; }

    [JsonPropertyName("album")]
    public required AlbumResponse Album { get; init; }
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
                : this.ReleaseDate, new CultureInfo("sv-SE"));
        }
    }
}