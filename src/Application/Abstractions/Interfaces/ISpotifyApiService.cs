using Application.Common.Models;

using SharedKernel;

namespace Application.Abstractions.Interfaces;

public interface ISpotifyApiService
{
    Task<Result<Track>> GetTrackAsync(string trackId);
}
