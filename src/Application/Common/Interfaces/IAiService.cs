using Application.Common.Models;

using Domain.Entities;

using SharedKernel;

namespace Application.Common.Interfaces;

public interface IAiService
{
    Task<Result<IReadOnlyList<BatchSongInformationItem>>> GetBatchSongInformationAsync(Song[] songs);

    Task<Result<QuizInformation>> GetQuizInformationAsync(Song[] songs);
}