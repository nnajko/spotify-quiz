using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Behaviors;

using FluentValidation;

using Infrastructure.Data;
using Infrastructure.Data.Interceptors;
using Infrastructure.DomainEvents;
using Infrastructure.Identity;
using Infrastructure.Jobs;
using Infrastructure.Options;
using Infrastructure.Services;
using Infrastructure.Services.Spotify;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Quartz;

namespace Infrastructure;

public static class InfrastructureServiceRegistration
{
    public static void AddInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.Services.AddValidatorsFromAssembly(typeof(InfrastructureServiceRegistration).Assembly, includeInternalTypes: true);

        builder.Services
            .AddOptionsWithFluentValidation<DbOptions>(DbOptions.SectionName)
            .AddOptionsWithFluentValidation<JwtOptions>(JwtOptions.SectionName)
            .AddOptionsWithFluentValidation<GeminiOptions>(GeminiOptions.SectionName)
            .AddOptionsWithFluentValidation<SpotifyOptions>(SpotifyOptions.SectionName)
            .AddOptionsWithFluentValidation<DefaultUserOptions>(DefaultUserOptions.SectionName);

        builder.Services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
        builder.Services.AddScoped<ISaveChangesInterceptor, DispatchDomainEventsInterceptor>();

        builder.Services
            .AddDbContext<ApplicationDbContext>((provider, options) =>
            {
                options.AddInterceptors(provider.GetServices<ISaveChangesInterceptor>());
                var dbOptions = provider.GetService<IOptions<DbOptions>>();
                options.UseSqlite(dbOptions!.Value.ConnectionString);
            });

        builder.Services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<ApplicationDbContext>());

        builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
        builder.Services.AddSingleton<ITokenProvider, TokenProvider>();
        builder.Services.AddScoped<DatabaseSeeder>();
        builder.Services.AddScoped<IJobTrigger, JobTrigger>();
        builder.Services.AddScoped<IAiService, GeminiService>();
        builder.Services.AddScoped<GenerateQuiz>();

        // Spotify API services
        builder.Services.AddSingleton<AuthTokenAccessorService>();
        builder.Services.AddHttpClient<SpotifyAuthHttpClient>();
        builder.Services.AddHttpClient<SpotifyHttpClient>();
        builder.Services.AddScoped<ISpotifyApiService, SpotifyApiService>();

        builder.Services.AddTransient<IDomainEventsDispatcher, DomainEventsDispatcher>();

        builder.Services
            .ConfigureOptions<QuartzConfiguration>()
            .AddQuartz();
        
        builder.Services.AddQuartzHostedService(options =>
        {
            options.WaitForJobsToComplete = true;
        });
    }
}