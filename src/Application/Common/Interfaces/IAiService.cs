using Application.Common.Models;

using Domain.Common;
using Domain.Entities;

using SharedKernel;

namespace Application.Common.Interfaces;

public interface IAiService
{
    Task<Result<SongInformation>> GetSongInformationAsync(string artist, string title);
    
    Task<Result<QuizInformation>> GetQuizInformationAsync(Song[] songs);
}
