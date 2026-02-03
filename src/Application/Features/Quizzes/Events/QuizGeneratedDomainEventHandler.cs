using Application.Common.Interfaces;

using Domain.Enums;
using Domain.Users;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Quizzes.Events;

internal sealed class QuizGeneratedDomainEventHandler(IApplicationDbContext context) : IDomainEventHandler<QuizGeneratedDomainEvent>
{
    public async Task Handle(QuizGeneratedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        return;
    }
}