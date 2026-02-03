using Application.Infrastructure;

using FluentValidation;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Application;

public static class DependencyInjection
{
    public static void AddApplication(this IHostApplicationBuilder builder)
    {
        var assembly = typeof(DependencyInjection).Assembly;
        builder.Services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        
        builder.Services.AddDomainEventsFromAssembly(assembly);
        
        builder.Services.AddMessagingFromAssembly(assembly);
    }
}