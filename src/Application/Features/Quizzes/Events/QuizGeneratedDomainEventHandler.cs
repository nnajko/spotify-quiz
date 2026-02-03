using Domain.Events;

using SharedKernel;

namespace Application.Features.Quizzes.Events;

internal sealed class QuizGeneratedDomainEventHandler : IDomainEventHandler<QuizGeneratedDomainEvent>
{
    public Task Handle(QuizGeneratedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}