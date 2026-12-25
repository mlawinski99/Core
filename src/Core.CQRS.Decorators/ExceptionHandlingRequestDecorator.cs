using Core.DomainTypes;
using Core.Logger;
using Core.ResultPattern;
using Microsoft.EntityFrameworkCore;

namespace Core.CQRS.Decorators;

internal class ExceptionHandlingRequestDecorator<TRequest, TResult>(
    IRequestHandler<TRequest, TResult> requestHandler,
    IAppLogger<ExceptionHandlingRequestDecorator<TRequest, TResult>> logger)
    : IRequestHandler<TRequest, TResult>
    where TRequest : IRequest<TResult>
    where TResult : IResult<TResult>
{
    public async Task<TResult> Handle(TRequest request, CancellationToken cancellationToken)
    {
        var handlerName = typeof(TRequest).Name;

        try
        {
            return await requestHandler.Handle(request, cancellationToken);
        }
        catch (DomainException ex)
        {
            logger.LogWarning("Domain rule violation in {Handler}: {Message}", handlerName, ex.Message);
            return TResult.UnprocessableEntity(ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogWarning("Concurrency conflict in {Handler}", handlerName);
            return TResult.Conflict("Entity was modified by another request");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("Request {Handler} was cancelled", handlerName);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception in handler {Handler}", handlerName);
            return TResult.InternalError();
        }
    }
}

internal sealed class ExceptionHandlingCommandDecorator<TCommand, TResult>(
    IRequestHandler<TCommand, TResult> requestHandler,
    IAppLogger<ExceptionHandlingRequestDecorator<TCommand, TResult>> logger)
    : ExceptionHandlingRequestDecorator<TCommand, TResult>(requestHandler, logger),
        ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : IResult<TResult>;

internal sealed class ExceptionHandlingQueryDecorator<TQuery, TResult>(
    IRequestHandler<TQuery, TResult> requestHandler,
    IAppLogger<ExceptionHandlingRequestDecorator<TQuery, TResult>> logger)
    : ExceptionHandlingRequestDecorator<TQuery, TResult>(requestHandler, logger),
        IQueryHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>
    where TResult : IResult<TResult>;
