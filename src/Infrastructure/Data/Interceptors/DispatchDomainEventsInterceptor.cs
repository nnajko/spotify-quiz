using Domain.Common;

using Infrastructure.DomainEvents;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using SharedKernel;

namespace Infrastructure.Data.Interceptors;

public class DispatchDomainEventsInterceptor(
    IDomainEventsDispatcher dispatcher
) : SaveChangesInterceptor
{
    // Store domain events before save, dispatch after save completes
    private List<IDomainEvent> _domainEvents = [];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        // Collect and clear domain events before save
        _domainEvents = CollectDomainEvents(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        // Collect and clear domain events before save
        _domainEvents = CollectDomainEvents(eventData.Context);

        return await base.SavingChangesAsync(eventData, result, cancellationToken).ConfigureAwait(false);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        // Dispatch domain events after save completes successfully
        DispatchDomainEvents().GetAwaiter().GetResult();

        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        // Dispatch domain events after save completes successfully
        await DispatchDomainEvents(cancellationToken).ConfigureAwait(false);

        return await base.SavedChangesAsync(eventData, result, cancellationToken).ConfigureAwait(false);
    }

    private static List<IDomainEvent> CollectDomainEvents(DbContext? context)
    {
        if (context == null)
        {
            return [];
        }

        var entities = context.ChangeTracker
            .Entries<BaseEntity>()
            .Where(e => e.Entity.DomainEvents.Count != 0)
            .Select(e => e.Entity)
            .ToArray();

        var domainEvents = entities
            .SelectMany(e => e.DomainEvents)
            .ToList();

        // Clear events from entities so they don't get dispatched again
        foreach (var entity in entities)
        {
            entity.ClearDomainEvents();
        }

        return domainEvents;
    }

    private async Task DispatchDomainEvents(CancellationToken cancellationToken = default)
    {
        if (_domainEvents.Count == 0)
        {
            return;
        }

        var eventsToDispatch = _domainEvents;
        _domainEvents = [];

        await dispatcher.DispatchAsync(eventsToDispatch, cancellationToken).ConfigureAwait(false);
    }
}
