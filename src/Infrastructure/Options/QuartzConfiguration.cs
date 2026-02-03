using Infrastructure.Jobs;

using Microsoft.Extensions.Options;

using Quartz;

namespace Infrastructure.Options;

internal sealed class QuartzConfiguration(
    IOptions<DbOptions> dbOptions
) : IConfigureNamedOptions<IServiceCollectionQuartzConfigurator>
{
    public void Configure(IServiceCollectionQuartzConfigurator options)
    {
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

        options.UsePersistentStore(persistentStoreOptions =>
        {
            persistentStoreOptions.UseSQLite(cfg =>
            {
                cfg.ConnectionString = dbOptions.Value.ConnectionString;
                cfg.TablePrefix = "scheduler.qrtz_";
            }, dataSourceName: "quiz");

            persistentStoreOptions.UseProperties = true;  
        });
    }

    public void Configure(string? name, IServiceCollectionQuartzConfigurator options)
    {
        Configure(options);
    }
}