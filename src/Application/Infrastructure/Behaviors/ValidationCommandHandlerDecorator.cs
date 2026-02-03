using Application.Abstractions.Messaging;

using FluentValidation;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Infrastructure.Behaviors;

internal sealed class ValidationCommandHandlerDecorator<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    IEnumerable<IValidator<TCommand>> validators
) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public async Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken = default)
    {
        if (!validators.Any())
        {
            return await inner.Handle(command, cancellationToken).ConfigureAwait(false);
        }

        var context = new ValidationContext<TCommand>(command);

        var validationResults = await Task.WhenAll(
            validators.Select(v => v.ValidateAsync(context, cancellationToken))
        ).ConfigureAwait(false);

        var failures = validationResults
            .SelectMany(r => r.Errors)
            .Where(f => f != null)
            .ToList();

        if (failures.Count != 0)
        {
            var errorMessages = string.Join("; ", failures.Select(f => f.ErrorMessage));
            return Result.Failure<TResponse>(ValidationErrors.ValidationFailed(errorMessages));
        }

        return await inner.Handle(command, cancellationToken).ConfigureAwait(false);
    }
}

internal sealed class ValidationCommandHandlerDecorator<TCommand>(
    ICommandHandler<TCommand> inner,
    IEnumerable<IValidator<TCommand>> validators
) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public async Task<Result> Handle(TCommand command, CancellationToken cancellationToken = default)
    {
        if (!validators.Any())
        {
            return await inner.Handle(command, cancellationToken).ConfigureAwait(false);
        }

        var context = new ValidationContext<TCommand>(command);

        var validationResults = await Task.WhenAll(
            validators.Select(v => v.ValidateAsync(context, cancellationToken))
        ).ConfigureAwait(false);

        var failures = validationResults
            .SelectMany(r => r.Errors)
            .Where(f => f != null)
            .ToList();

        if (failures.Count != 0)
        {
            var errorMessages = string.Join("; ", failures.Select(f => f.ErrorMessage));
            return Result.Failure(ValidationErrors.ValidationFailed(errorMessages));
        }

        return await inner.Handle(command, cancellationToken).ConfigureAwait(false);
    }
}
