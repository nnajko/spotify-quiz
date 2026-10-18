using Application.Behaviors;

using FluentValidation;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Application;

public static class ApplicationServiceRegistration
{
    public static void AddApplication(this IHostApplicationBuilder builder)
    {
        var assembly = typeof(ApplicationServiceRegistration).Assembly;
        builder.Services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        builder.Services.AddDomainEventsFromAssembly(assembly);

        builder.Services.AddMessagingFromAssembly(assembly);

        builder.Services.AddScoped<Features.Quizzes.IQuizReadyNotifier, Features.Quizzes.QuizReadyNotifier>();
        builder.Services.AddScoped<Features.Mailings.MailingComposer>();
    }
}