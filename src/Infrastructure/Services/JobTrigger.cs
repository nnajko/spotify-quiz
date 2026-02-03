using Application.Abstractions.Interfaces;

using Domain.Entities;

using Infrastructure.Jobs;

using Quartz;

namespace Infrastructure.Services;

public class JobTrigger(ISchedulerFactory schedulerFactory) : IJobTrigger
{
    public async Task<string> TriggerGenerateQuizJob(Guid quizId, Song[] songs)
    {
        var scheduler = await schedulerFactory.GetScheduler().ConfigureAwait(false);
        
        var jobData = new JobDataMap
        {
            { "QuizId", quizId },
            { "Songs", songs }
        };
        
        var trigger = TriggerBuilder
            .Create()
            .ForJob(GenerateQuizJob.Name)
            .WithIdentity($"trigger-generate-quiz-{quizId}")
            .UsingJobData(jobData)
            .StartNow()
            .Build();

        await scheduler.ScheduleJob(trigger).ConfigureAwait(false);

        return trigger.JobKey.Name;
    }
}