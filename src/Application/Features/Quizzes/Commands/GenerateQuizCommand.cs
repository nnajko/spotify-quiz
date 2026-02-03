using System.Collections.ObjectModel;

using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Common.Models;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

public sealed record GenerateQuizCommand : ICommand<JobInstance>
{
    public required ReadOnlyCollection<Guid> SongIds { get; init; }
}

internal sealed class GenerateQuizCommandHandler(
    IApplicationDbContext context,
    IJobTrigger jobTrigger
) : ICommandHandler<GenerateQuizCommand, JobInstance>
{
    public async Task<Result<JobInstance>> Handle(GenerateQuizCommand command, CancellationToken cancellationToken = default)
    {
        if (command.SongIds.Count < 2)
        {
            return Result.Failure<JobInstance>(QuizErrors.InsufficientSongs);
        }

        var songs = await context.Songs.Where(x => command.SongIds.Contains(x.Id)).ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        if (songs.Length != command.SongIds.Count)
        {
            return Result.Failure<JobInstance>(SongErrors.NotFound);
        }

        var quizId = Guid.NewGuid();

        var jobKey = await jobTrigger.TriggerGenerateQuizJob(quizId, songs).ConfigureAwait(false);
        
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new JobInstance
        {
            Identifier = jobKey
        };
    }
}