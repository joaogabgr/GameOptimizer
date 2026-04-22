using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Application.Telemetry;

public sealed record GetBootMetricsQuery(int Limit = 10) : IQuery<IReadOnlyList<BootMetrics>>;

public sealed class GetBootMetricsQueryHandler : IQueryHandler<GetBootMetricsQuery, IReadOnlyList<BootMetrics>>
{
    private readonly IBootMetricsReader _reader;

    public GetBootMetricsQueryHandler(IBootMetricsReader reader) => _reader = reader;

    public Task<IReadOnlyList<BootMetrics>> HandleAsync(GetBootMetricsQuery query, CancellationToken ct = default)
        => _reader.GetLastBootsAsync(query.Limit, ct);
}
