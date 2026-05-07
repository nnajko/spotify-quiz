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
    }
}
