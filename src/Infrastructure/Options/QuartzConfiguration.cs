using Infrastructure.Jobs;

using Quartz;

namespace Infrastructure.Options;

internal static class QuartzConfiguration
{
    public static void Configure(IServiceCollectionQuartzConfigurator options)
    {
        // Use in-memory store (jobs are re-registered on each app startup)
        options.UseInMemoryStore();

        options.AddJob<GenerateQuizJob>(c => c
            .StoreDurably()
            .WithIdentity(GenerateQuizJob.Name));

        options.AddJob<CleanupExpiredRefreshTokensJob>(c => c
            .WithIdentity(CleanupExpiredRefreshTokensJob.Name));

        options.AddTrigger(c => c
            .ForJob(CleanupExpiredRefreshTokensJob.Name)
            .WithIdentity(CleanupExpiredRefreshTokensJob.TriggerName)
            .WithCronSchedule("0 0 * * * ?") // Run every hour at minute 0
            .WithDescription("Trigger for cleaning up expired refresh tokens"));

        options.AddJob<DataRetentionJob>(c => c
            .WithIdentity(DataRetentionJob.Name));

        options.AddTrigger(c => c
            .ForJob(DataRetentionJob.Name)
            .WithIdentity(DataRetentionJob.TriggerName)
            // 01:30 UTC = 02:30/03:30 Swedish time. UTC on purpose: the Alpine image has no tzdata.
            .WithCronSchedule("0 30 1 * * ?", s => s.InTimeZone(TimeZoneInfo.Utc))
            .WithDescription("Deletes or anonymizes personal data past its retention period"));

        options.AddJob<SweepStuckQuizGenerationsJob>(c => c
            .WithIdentity(SweepStuckQuizGenerationsJob.Name));

        options.AddTrigger(c => c
            .ForJob(SweepStuckQuizGenerationsJob.Name)
            .WithIdentity(SweepStuckQuizGenerationsJob.TriggerName)
            // SimpleSchedule (not Cron) so it always fires 30s after startup and every 5
            // minutes after that, regardless of wall-clock alignment.
            .StartAt(DateTimeOffset.UtcNow.AddSeconds(30))
            .WithSimpleSchedule(s => s
                .WithIntervalInMinutes(5)
                .RepeatForever())
            .WithDescription("Marks crashed quiz generation jobs as failed and refunds the credit"));

        options.AddJob<SendReengagementEmailsJob>(c => c
            .WithIdentity(SendReengagementEmailsJob.Name));

        options.AddTrigger(c => c
            .ForJob(SendReengagementEmailsJob.Name)
            .WithIdentity(SendReengagementEmailsJob.TriggerName)
            // Polls often; the job itself enforces the configured interval between batches.
            .StartAt(DateTimeOffset.UtcNow.AddMinutes(1))
            .WithSimpleSchedule(s => s
                .WithIntervalInMinutes(5)
                .RepeatForever())
            .WithDescription("Sends queued re-engagement emails in paced batches"));

        options.AddJob<SendMailingsJob>(c => c
            .WithIdentity(SendMailingsJob.Name));

        options.AddTrigger(c => c
            .ForJob(SendMailingsJob.Name)
            .WithIdentity(SendMailingsJob.TriggerName)
            // Once a minute: each run sends at most Mailings:PerMinute emails
            .StartAt(DateTimeOffset.UtcNow.AddSeconds(45))
            .WithSimpleSchedule(s => s
                .WithIntervalInMinutes(1)
                .RepeatForever())
            .WithDescription("Sends admin mailings in paced batches"));

        options.AddJob<ModerateQuizJob>(c => c
            .StoreDurably()
            .WithIdentity(ModerateQuizJob.Name));

        options.AddJob<SweepUnmoderatedQuizzesJob>(c => c
            .WithIdentity(SweepUnmoderatedQuizzesJob.Name));

        options.AddTrigger(c => c
            .ForJob(SweepUnmoderatedQuizzesJob.Name)
            .WithIdentity(SweepUnmoderatedQuizzesJob.TriggerName)
            // Reviews are queued in memory, so a restart can drop them; this picks them up again.
            .StartAt(DateTimeOffset.UtcNow.AddMinutes(2))
            .WithSimpleSchedule(s => s
                .WithIntervalInMinutes(15)
                .RepeatForever())
            .WithDescription("Queues moderation reviews for pending quizzes that never got one"));
    }
}
