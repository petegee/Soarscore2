// Hand-rolled over IServiceProvider so it is inspectable here. Its one behaviour step is the
// optional authorization pipeline, consulted before any handler is resolved.

using System.Diagnostics.CodeAnalysis;
using Soarscore.Application.Auth;
using Soarscore.Domain;

namespace Soarscore.Application;

// TResult is a phantom type parameter: it ties a command (or query) to its result
// type for the handler constraints below, so the marker itself never uses it.
// ReSharper disable UnusedTypeParameter
[SuppressMessage("Design", "CA1040:Avoid empty interfaces",
    Justification = "Deliberate compile-time marker (WI-3): constrains ICommandHandler<TCommand, TResult> to command records. A generic type constraint requires an interface or class — the attribute alternative CA1040 suggests is structurally unavailable here.")]
public interface ICommand<TResult>;

[SuppressMessage("Design", "CA1040:Avoid empty interfaces",
    Justification = "Deliberate compile-time marker (WI-3): constrains IQueryHandler<TQuery, TResult> to query records. A generic type constraint requires an interface or class — the attribute alternative CA1040 suggests is structurally unavailable here.")]
public interface IQuery<TResult>;
// ReSharper restore UnusedTypeParameter

public interface ICommandHandler<in TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    Task<Result<TResult>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

public interface IQueryHandler<in TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    Task<Result<TResult>> HandleAsync(TQuery query, CancellationToken cancellationToken);
}

public interface IDispatcher
{
    Task<Result<TResult>> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default);

    Task<Result<TResult>> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default);
}

public sealed class Dispatcher(IServiceProvider services) : IDispatcher
{
    public Task<Result<TResult>> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Invoke<TResult>(typeof(ICommandHandler<,>), command, cancellationToken);
    }

    public Task<Result<TResult>> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return Invoke<TResult>(typeof(IQueryHandler<,>), query, cancellationToken);
    }

    private async Task<Result<TResult>> Invoke<TResult>(Type openHandlerType, object message, CancellationToken cancellationToken)
    {
        // Without a pipeline (none-mode) nothing is enforced; with one, a denial returns before the
        // handler is resolved.
        if (services.GetService(typeof(IAuthorizationPipeline)) is IAuthorizationPipeline pipeline)
        {
            var outcome = await pipeline.AuthorizeAsync(message, cancellationToken);
            if (!outcome.Allowed)
            {
                return Result<TResult>.Failure(outcome.Code!, outcome.Message!);
            }
        }

        var handlerType = openHandlerType.MakeGenericType(message.GetType(), typeof(TResult));
        var handler = services.GetService(handlerType)
            ?? throw new InvalidOperationException($"No handler registered for {message.GetType().Name} (expected {handlerType.Name}).");

        var handleMethod = handlerType.GetMethod("HandleAsync")
            ?? throw new MissingMethodException(handlerType.FullName, "HandleAsync");

        var task = (Task<Result<TResult>>)handleMethod.Invoke(handler, [message, cancellationToken])!;
        return await task;
    }
}
