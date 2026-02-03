using Application.Abstractions.Messaging;

using Domain.Common;

using Microsoft.Extensions.Logging;

using Serilog.Context;

using SharedKernel;

namespace Application.Common.Decorators;

internal static partial class LoggingDecorator
{
    internal sealed partial class CommandHandler<TCommand, TResponse>(
        ICommandHandler<TCommand, TResponse> innerHandler,
        ILogger<ICommandHandler<TCommand, TResponse>> logger
    ) : ICommandHandler<TCommand, TResponse>
        where TCommand : ICommand<TResponse>
    {
        public async Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken = default)
        {
            var commandName = typeof(TCommand).Name;

            LogProcessingCommandCommand(logger, commandName);

            var result = await innerHandler.Handle(command, cancellationToken).ConfigureAwait(false);

            if (result.IsSuccess)
            {
                LogCompletedCommandCommand(logger, commandName);
            }
            else
            {
                using (LogContext.PushProperty("Error", result.ApplicationError, true))
                {
                    LogCompletedCommandCommandWithError(logger, commandName);
                }
            }

            return result;
        }

        [LoggerMessage(LogLevel.Information, "Processing command {command}")]
        static partial void LogProcessingCommandCommand(ILogger<ICommandHandler<TCommand, TResponse>> logger,
            string command);

        [LoggerMessage(LogLevel.Information, "Completed command {command}")]
        static partial void LogCompletedCommandCommand(ILogger<ICommandHandler<TCommand, TResponse>> logger,
            string command);

        [LoggerMessage(LogLevel.Error, "Completed command {command} with error")]
        static partial void LogCompletedCommandCommandWithError(ILogger<ICommandHandler<TCommand, TResponse>> logger,
            string command);
    }

    internal sealed partial class CommandBaseHandler<TCommand>(
        ICommandHandler<TCommand> innerHandler,
        ILogger<ICommandHandler<TCommand>> logger
    ) : ICommandHandler<TCommand>
        where TCommand : ICommand
    {
        public async Task<Result> Handle(TCommand command, CancellationToken cancellationToken = default)
        {
            var commandName = typeof(TCommand).Name;

            LogProcessingCommandCommand(logger, commandName);

            var result = await innerHandler.Handle(command, cancellationToken).ConfigureAwait(false);

            if (result.IsSuccess)
            {
                LogCompletedCommandCommand(logger, commandName);
            }
            else
            {
                using (LogContext.PushProperty("Error", result.ApplicationError, true))
                {
                    LogCompletedCommandCommandWithError(logger, commandName);
                }
            }

            return result;
        }

        [LoggerMessage(LogLevel.Information, "Processing command {command}")]
        static partial void LogProcessingCommandCommand(ILogger<ICommandHandler<TCommand>> logger, string command);

        [LoggerMessage(LogLevel.Information, "Completed command {command}")]
        static partial void LogCompletedCommandCommand(ILogger<ICommandHandler<TCommand>> logger, string command);

        [LoggerMessage(LogLevel.Error, "Completed command {command} with error")]
        static partial void LogCompletedCommandCommandWithError(ILogger<ICommandHandler<TCommand>> logger,
            string command);
    }

    internal sealed partial class QueryHandler<TQuery, TResponse>(
        IQueryHandler<TQuery, TResponse> innerHandler,
        ILogger<IQueryHandler<TQuery, TResponse>> logger
    ) : IQueryHandler<TQuery, TResponse>
        where TQuery : IQuery<TResponse>
    {
        public async Task<Result<TResponse>> Handle(TQuery query, CancellationToken cancellationToken = default)
        {
            var queryName = typeof(TQuery).Name;

            LogProcessingQueryQuery(logger, queryName);

            var result = await innerHandler.Handle(query, cancellationToken).ConfigureAwait(false);

            if (result.IsSuccess)
            {
                LogCompletedQueryQuery(logger, queryName);
            }
            else
            {
                using (LogContext.PushProperty("Error", result.ApplicationError, true))
                {
                    LogCompletedQueryQueryWithError(logger, queryName);
                }
            }

            return result;
        }

        [LoggerMessage(LogLevel.Information, "Processing query {query}")]
        static partial void LogProcessingQueryQuery(ILogger<IQueryHandler<TQuery, TResponse>> logger, string query);

        [LoggerMessage(LogLevel.Information, "Completed query {query}")]
        static partial void LogCompletedQueryQuery(ILogger<IQueryHandler<TQuery, TResponse>> logger, string query);

        [LoggerMessage(LogLevel.Error, "Completed query {query} with error")]
        static partial void LogCompletedQueryQueryWithError(ILogger<IQueryHandler<TQuery, TResponse>> logger,
            string query);
    }
}