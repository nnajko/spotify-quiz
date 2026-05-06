using Application.Common.Models;

using SharedKernel;

namespace Application.Abstractions.Interfaces;

public interface ISpotifyApiService
{
    Task<Result<Track>> GetTrackAsync(string trackId);
    Task<Result<IReadOnlyList<Track>>> GetTracksAsync(IReadOnlyList<string> trackIds);
    Task<Result<IReadOnlyList<Track>>> GetPlaylistTracksAsync(string playlistId);
}