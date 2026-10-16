using Application.Abstractions.Interfaces;
using Application.Common.Models;

using Domain.Entities;
using Domain.Enums;

using Infrastructure.Jobs;

using Quartz;

namespace Infrastructure.Services;

public class JobTrigger(ISchedulerFactory schedulerFactory) : IJobTrigger
{
    public async Task<string> TriggerGenerateQuizJob(Guid quizId, Song[] songs, Guid? ownerId, QuizRound[]? rounds = null, QuizStyle style = QuizStyle.Classic, string? sourcePlaylistIds = null, QuizGenerationExtras? extras = null)
    {
        var scheduler = await schedulerFactory.GetScheduler().ConfigureAwait(false);

        var jobData = new JobDataMap
        {
            { "QuizId", quizId },
            { "Songs", songs },
            { "OwnerId", ownerId },
            { "Rounds", rounds },
            { "Style", style.ToString() },
            { "SourcePlaylists", sourcePlaylistIds }
        };
        QuizGenerationExtrasJobData.Write(jobData, extras);

        var jobKey = new JobKey(GenerateQuizJob.Name);

        // Check if job exists, if not add it
        if (!await scheduler.CheckExists(jobKey).ConfigureAwait(false))
        {
            var jobDetail = JobBuilder.Create<GenerateQuizJob>()
                .WithIdentity(jobKey)
                .StoreDurably()
                .Build();

            await scheduler.AddJob(jobDetail, true).ConfigureAwait(false);
        }

        var trigger = TriggerBuilder
            .Create()
            .ForJob(jobKey)
            .WithIdentity($"trigger-generate-quiz-{quizId}")
            .UsingJobData(jobData)
            .StartNow()
            .Build();

        await scheduler.ScheduleJob(trigger).ConfigureAwait(false);

        return trigger.JobKey.Name;
    }

    public async Task<string> TriggerGenerateTriviaQuizJob(Guid quizId, string topic, int questionCount, Guid? ownerId, QuizStyle style = QuizStyle.Classic, QuizGenerationExtras? extras = null)
    {
        var scheduler = await schedulerFactory.GetScheduler().ConfigureAwait(false);

        var jobData = new JobDataMap
        {
            { "QuizId", quizId },
            { GenerateQuizJob.TriviaTopicKey, topic },
            { GenerateQuizJob.TriviaQuestionCountKey, questionCount },
            { "OwnerId", ownerId },
            { "Style", style.ToString() }
        };
        QuizGenerationExtrasJobData.Write(jobData, extras);

        var jobKey = new JobKey(GenerateQuizJob.Name);
        if (!await scheduler.CheckExists(jobKey).ConfigureAwait(false))
        {
            var jobDetail = JobBuilder.Create<GenerateQuizJob>()
                .WithIdentity(jobKey)
                .StoreDurably()
                .Build();

            await scheduler.AddJob(jobDetail, true).ConfigureAwait(false);
        }

        var trigger = TriggerBuilder
            .Create()
            .ForJob(jobKey)
            .WithIdentity($"trigger-generate-trivia-{quizId}")
            .UsingJobData(jobData)
            .StartNow()
            .Build();

        await scheduler.ScheduleJob(trigger).ConfigureAwait(false);

        return trigger.JobKey.Name;
    }

    public async Task<string> TriggerUpdateSongsAndGenerateQuizJob(Guid quizId, Guid[] songIds, Guid? ownerId, QuizRound[]? rounds = null, QuizStyle style = QuizStyle.Classic, string? sourcePlaylistIds = null, QuizGenerationExtras? extras = null)
    {
        var scheduler = await schedulerFactory.GetScheduler().ConfigureAwait(false);

        var jobData = new JobDataMap
        {
            { "QuizId", quizId },
            { "SongIds", songIds },
            { "OwnerId", ownerId },
            { "Rounds", rounds },
            { "Style", style.ToString() },
            { "SourcePlaylists", sourcePlaylistIds }
        };
        QuizGenerationExtrasJobData.Write(jobData, extras);

        var jobKey = new JobKey(UpdateSongsJob.Name);

        // Check if job exists, if not add it
        if (!await scheduler.CheckExists(jobKey).ConfigureAwait(false))
        {
            var jobDetail = JobBuilder.Create<UpdateSongsJob>()
                .WithIdentity(jobKey)
                .StoreDurably()
                .Build();

            await scheduler.AddJob(jobDetail, true).ConfigureAwait(false);
        }

        var trigger = TriggerBuilder
            .Create()
            .ForJob(jobKey)
            .WithIdentity($"trigger-update-songs-{quizId}")
            .UsingJobData(jobData)
            .StartNow()
            .Build();

        await scheduler.ScheduleJob(trigger).ConfigureAwait(false);

        return trigger.JobKey.Name;
    }

    public async Task TriggerBackfillSongPreviewsJob()
    {
        var scheduler = await schedulerFactory.GetScheduler().ConfigureAwait(false);

        var jobKey = new JobKey(BackfillSongPreviewsJob.Name);

        if (!await scheduler.CheckExists(jobKey).ConfigureAwait(false))
        {
            var jobDetail = JobBuilder.Create<BackfillSongPreviewsJob>()
                .WithIdentity(jobKey)
                .StoreDurably()
                .Build();

            await scheduler.AddJob(jobDetail, true).ConfigureAwait(false);
        }

        // Single-shot trigger named with a timestamp so multiple runs don't collide.
        var trigger = TriggerBuilder
            .Create()
            .ForJob(jobKey)
            .WithIdentity($"trigger-backfill-previews-{Guid.NewGuid()}")
            .StartNow()
            .Build();

        await scheduler.ScheduleJob(trigger).ConfigureAwait(false);
    }

    public async Task TriggerRecheckSongYearsJob()
    {
        var scheduler = await schedulerFactory.GetScheduler().ConfigureAwait(false);

        var jobKey = new JobKey(RecheckSongYearsJob.Name);

        if (!await scheduler.CheckExists(jobKey).ConfigureAwait(false))
        {
            var jobDetail = JobBuilder.Create<RecheckSongYearsJob>()
                .WithIdentity(jobKey)
                .StoreDurably()
                .Build();

            await scheduler.AddJob(jobDetail, true).ConfigureAwait(false);
        }

        var trigger = TriggerBuilder
            .Create()
            .ForJob(jobKey)
            .WithIdentity($"trigger-recheck-years-{Guid.NewGuid()}")
            .StartNow()
            .Build();

        await scheduler.ScheduleJob(trigger).ConfigureAwait(false);
    }
}
