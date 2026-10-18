using Application.Abstractions.Interfaces;
using Application.Behaviors;
using Application.Common.Interfaces;

using FluentValidation;

using Infrastructure.Data;
using Infrastructure.Data.Interceptors;
using Infrastructure.DomainEvents;
using Infrastructure.Identity;
using Infrastructure.Jobs;
using Infrastructure.Options;
using Infrastructure.Services;
using Infrastructure.Services.Cdn;
using Infrastructure.Services.Deezer;
using Infrastructure.Services.ITunes;
using Infrastructure.Services.LiveGames;
using Infrastructure.Services.Previews;
using Infrastructure.Services.Spotify;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

using Quartz;

namespace Infrastructure;

public static class InfrastructureServiceRegistration
{
    public static void AddInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.Services.AddLocalization();
        builder.Services.AddValidatorsFromAssembly(typeof(InfrastructureServiceRegistration).Assembly, includeInternalTypes: true);

        builder.Services
            .AddOptionsWithFluentValidation<DbOptions>(DbOptions.SectionName)
            .AddOptionsWithFluentValidation<JwtOptions>(JwtOptions.SectionName)
            .AddOptionsWithFluentValidation<GeminiOptions>(GeminiOptions.SectionName)
            .AddOptionsWithFluentValidation<SpotifyOptions>(SpotifyOptions.SectionName)
            .AddOptionsWithFluentValidation<StripeOptions>(StripeOptions.SectionName)
            .AddOptionsWithFluentValidation<DefaultUserOptions>(DefaultUserOptions.SectionName)
            .AddOptionsWithFluentValidation<CorsOptions>(CorsOptions.SectionName)
            .AddOptionsWithFluentValidation<SmtpOptions>(SmtpOptions.SectionName)
            .AddOptionsWithFluentValidation<UnsplashOptions>(UnsplashOptions.SectionName)
            .AddOptionsWithFluentValidation<QuizOptions>(QuizOptions.SectionName)
            .AddOptionsWithFluentValidation<GoogleOptions>(GoogleOptions.SectionName)
            .AddOptionsWithFluentValidation<RetentionOptions>(RetentionOptions.SectionName)
            .AddOptionsWithFluentValidation<LegalOptions>(LegalOptions.SectionName);

        builder.Services
            .ConfigureOptions<ConfigureCorsOptions>()
            .AddCors();

        builder.Services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
        builder.Services.AddScoped<ISaveChangesInterceptor, DispatchDomainEventsInterceptor>();

        builder.Services
            .AddDbContext<ApplicationDbContext>((provider, options) =>
            {
                options.AddInterceptors(provider.GetServices<ISaveChangesInterceptor>());
                var dbOptions = provider.GetService<IOptions<DbOptions>>();
                options.UseNpgsql(dbOptions!.Value.ConnectionString);

                // Suppress pending model changes warning during migrations
                options.ConfigureWarnings(w =>
                    w.Ignore(RelationalEventId.PendingModelChangesWarning));
            });

        builder.Services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<ApplicationDbContext>());

        builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
        builder.Services.AddSingleton<ITokenProvider, TokenProvider>();
        builder.Services.AddScoped<DatabaseSeeder>();
        builder.Services.AddScoped<IJobTrigger, JobTrigger>();
        builder.Services.AddScoped<IJobStatusService, JobStatusService>();
        builder.Services.AddSingleton<IBackfillStatusService, BackfillStatusService>();
        builder.Services.AddSingleton<ISongYearRecheckStatusService, SongYearRecheckStatusService>();
        builder.Services.AddSingleton<IQuizSettings, QuizSettings>();
        builder.Services.AddSingleton<IGoogleTokenValidator, GoogleTokenValidator>();
        builder.Services.AddScoped<IAiService, GeminiService>();
        builder.Services.AddSingleton<IQuizPromptPreview, QuizPromptPreview>();
        builder.Services.AddScoped<ICreditService, CreditService>();
        builder.Services.AddScoped<IPaymentService, StripePaymentService>();
        builder.Services.AddScoped<IEmailService, EmailService>();
        builder.Services.AddSingleton<IContactEmailSettings, ContactEmailSettings>();

        // Re-engagement campaign for users whose verification email never arrived
        builder.Services.AddOptionsWithFluentValidation<ReengagementOptions>(ReengagementOptions.SectionName);
        builder.Services.AddSingleton<IReengagementSettings, ReengagementSettings>();

        // Admin mailings ("Utskick"): pacing and signed unsubscribe links
        builder.Services.AddOptionsWithFluentValidation<MailingOptions>(MailingOptions.SectionName);
        builder.Services.AddSingleton<IMailingSettings, MailingSettings>();
        builder.Services.AddSingleton<IMailingUnsubscribeTokens, MailingUnsubscribeTokens>();
        builder.Services.AddSingleton<IRateLimitService, RateLimitService>();

        // Automated quiz moderation (word list + Gemini review), Shadow mode by default
        builder.Services.AddOptionsWithFluentValidation<ModerationOptions>(ModerationOptions.SectionName);
        builder.Services.AddSingleton<IModerationSettings, ModerationSettings>();
        builder.Services.AddScoped<IQuizModerationAi, GeminiModerationService>();
        builder.Services.AddScoped<IModerationJobTrigger, ModerationJobTrigger>();

        // Phone multiplayer: in-memory game state (single API instance) + idle cleanup
        builder.Services.AddSingleton<Application.Features.LiveGames.ILiveGameStore, InMemoryLiveGameStore>();
        builder.Services.AddHostedService<LiveGameCleanupService>();
        builder.Services.AddSingleton<Application.Features.RemoteControl.IRemoteSessionStore,
            Application.Features.RemoteControl.InMemoryRemoteSessionStore>();
        builder.Services.AddHostedService<RemoteSessionCleanupService>();
        builder.Services.AddSingleton<Application.Features.TvDisplay.ITvScreenStore,
            Application.Features.TvDisplay.InMemoryTvScreenStore>();
        builder.Services.AddHostedService<TvScreenCleanupService>();
        builder.Services.AddSingleton<IUserPresence, Services.Presence.InMemoryUserPresence>();
        builder.Services.AddScoped<GenerateQuiz>();

        // Caching services
        builder.Services.AddMemoryCache();
        builder.Services.AddSingleton<ICacheService, MemoryCacheService>();
        builder.Services.AddSingleton<ICacheInvalidationService, CacheInvalidationService>();
        AddCdnCachePurging(builder.Services, builder.Configuration);

        // Unsplash API service
        builder.Services.AddHttpClient<IImageSearchService, UnsplashImageService>((provider, client) =>
            {
                var unsplashOptions = provider.GetRequiredService<IOptions<UnsplashOptions>>();
                client.BaseAddress = new Uri("https://api.unsplash.com/");
                client.DefaultRequestHeaders.Add("Authorization", $"Client-ID {unsplashOptions.Value.AccessKey}");
            })
            .AddStandardResilienceHandler();

        // Spotify API services
        builder.Services.AddSingleton<AuthTokenAccessorService>();
        builder.Services.AddHttpClient<SpotifyAuthHttpClient>();
        builder.Services.AddHttpClient<SpotifyHttpClient>()
            .AddStandardResilienceHandler();
        builder.Services.AddScoped<ISpotifyApiService, SpotifyApiService>();

        // Preview-clip lookup chain. Spotify's preview_url is preferred at the call site;
        // when it's missing, we fall through these providers in order until we get a hit.
        builder.Services.AddHttpClient<ITunesPreviewService>(client =>
            {
                client.BaseAddress = new Uri("https://itunes.apple.com/");
            })
            .AddStandardResilienceHandler();
        builder.Services.AddHttpClient<DeezerPreviewService>(client =>
            {
                client.BaseAddress = new Uri("https://api.deezer.com/");
            })
            .AddStandardResilienceHandler();
        builder.Services.AddScoped<IPreviewSource>(sp => sp.GetRequiredService<ITunesPreviewService>());
        builder.Services.AddScoped<IPreviewSource>(sp => sp.GetRequiredService<DeezerPreviewService>());
        builder.Services.AddScoped<Application.Common.Interfaces.IPreviewRefresher, Services.Previews.PreviewRefresher>();
        builder.Services.AddScoped<IPreviewLookupService, CompositePreviewLookupService>();

        builder.Services.AddTransient<IDomainEventsDispatcher, DomainEventsDispatcher>();

        builder.Services.AddQuartz(QuartzConfiguration.Configure);

        builder.Services.AddQuartzHostedService(options =>
        {
            options.WaitForJobsToComplete = true;
        });
    }

    /// <summary>
    /// Cloudflare cache purging: purges are queued by <see cref="ICdnCacheInvalidator"/> and sent by a
    /// background worker. Without Cloudflare:ZoneId and Cloudflare:ApiToken the invalidator is a
    /// no-op and the worker only logs that purging is disabled.
    /// </summary>
    internal static void AddCdnCachePurging(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptionsWithFluentValidation<CloudflareOptions>(CloudflareOptions.SectionName);
        services.TryAddSingleton(TimeProvider.System);

        CloudflareOptions cloudflare = configuration
            .GetSection(CloudflareOptions.SectionName)
            .Get<CloudflareOptions>() ?? new CloudflareOptions();

        services.AddSingleton<CdnPurgeQueue>();
        services.AddSingleton(sp => new CdnPurgeUrls(sp.GetRequiredService<IOptions<CloudflareOptions>>().Value.SiteUrl));
        services.AddSingleton(CdnPurgeTimings.Default);
        services.AddHttpClient<CloudflarePurgeClient>(client =>
            {
                client.BaseAddress = new Uri("https://api.cloudflare.com/client/v4/");
            })
            .AddStandardResilienceHandler();
        services.AddHostedService<CloudflareCachePurgeWorker>();

        if (cloudflare.IsEnabled)
        {
            services.AddSingleton<ICdnCacheInvalidator, CloudflareCdnCacheInvalidator>();
        }
        else
        {
            services.AddSingleton<ICdnCacheInvalidator>(NoOpCdnCacheInvalidator.Instance);
        }
    }
}