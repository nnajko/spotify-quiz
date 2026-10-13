using Application.Abstractions.Messaging;
using Application.Features.Moderation.Commands;

using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

/// <summary>
/// Runs the automated moderation review of one quiz. Never throws: on any failure the quiz simply
/// stays in the admin queue.
/// </summary>
internal sealed partial class ModerateQuizJob(
    ICommandHandler<RunQuizModerationCommand> handler,
    ILogger<ModerateQuizJob> logger
) : IJob
{
    internal const string Name = nameof(ModerateQuizJob);
    internal const string QuizIdKey = "QuizId";

    public async Task Execute(IJobExecutionContext context)
    {
        if (!Guid.TryParse(context.MergedJobDataMap.GetString(QuizIdKey), out var quizId))
        {
            LogInvalidQuizId(logger);
            return;
        }

        try
        {
            var result = await handler
                .Handle(new RunQuizModerationCommand { QuizId = quizId }, context.CancellationToken)
                .ConfigureAwait(false);

            if (result.IsFailure)
            {
                LogFailed(logger, quizId, result.ApplicationError.Message);
            }
        }
#pragma warning disable CA1031 // A failed review must never crash the scheduler; the quiz stays pending for a human.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogCrashed(logger, quizId, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Moderation job started without a valid quiz id")]
    private static partial void LogInvalidQuizId(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Moderation of quiz {QuizId} failed: {Error}")]
    private static partial void LogFailed(ILogger logger, Guid quizId, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Moderation of quiz {QuizId} crashed; it stays in the admin queue")]
    private static partial void LogCrashed(ILogger logger, Guid quizId, Exception exception);
}
