namespace GameOptimizer.Application.Abstractions;

/// <summary>
/// Marker de query (leitura). CQRS-lite sem MediatR.
/// </summary>
public interface IQuery<TResult>;

public interface IQueryHandler<in TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    Task<TResult> HandleAsync(TQuery query, CancellationToken ct = default);
}
