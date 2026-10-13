using Application.Abstractions.Interfaces;

using Infrastructure.Jobs;

using Quartz;

namespace Infrastructure.Services;

internal sealed class ModerationJobTrigger(ISchedulerFactory schedulerFactory) : IModerationJobTrigger
{
    public async Task TriggerQuizReviewAsync(Guid quizId, TimeSpan? delay = null)
    {
        var scheduler = await schedulerFactory.GetScheduler().ConfigureAwait(false);
        var jobKey = new JobKey(ModerateQuizJob.Name);

        if (!await scheduler.CheckExists(jobKey).ConfigureAwait(false))
        {
            var jobDetail = JobBuilder.Create<ModerateQuizJob>()
                .WithIdentity(jobKey)
                .StoreDurably()
                .Build();

            await scheduler.AddJob(jobDetail, true).ConfigureAwait(false);
        }

        var trigger = TriggerBuilder
            .Create()
            .ForJob(jobKey)
            .WithIdentity($"trigger-moderate-quiz-{quizId}-{Guid.NewGuid():N}")
            .UsingJobData(ModerateQuizJob.QuizIdKey, quizId.ToString())
            .StartAt(DateTimeOffset.UtcNow.Add(delay ?? TimeSpan.Zero))
            .Build();

        await scheduler.ScheduleJob(trigger).ConfigureAwait(false);
    }
}
