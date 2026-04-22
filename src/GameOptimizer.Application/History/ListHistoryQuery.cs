using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Application.History;

public sealed record ListHistoryQuery(int Limit = 50) : IQuery<IReadOnlyList<RuleExecution>>;

public sealed class ListHistoryQueryHandler : IQueryHandler<ListHistoryQuery, IReadOnlyList<RuleExecution>>
{
    private readonly IRuleExecutionRepository _executions;

    public ListHistoryQueryHandler(IRuleExecutionRepository executions) => _executions = executions;

    public Task<IReadOnlyList<RuleExecution>> HandleAsync(ListHistoryQuery query, CancellationToken ct = default)
        => _executions.GetHistoryAsync(query.Limit, ct);
}
