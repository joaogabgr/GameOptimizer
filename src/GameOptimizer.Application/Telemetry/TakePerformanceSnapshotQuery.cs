using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Application.Telemetry;

public sealed record TakePerformanceSnapshotQuery : IQuery<PerformanceSnapshot>;

public sealed class TakePerformanceSnapshotQueryHandler
    : IQueryHandler<TakePerformanceSnapshotQuery, PerformanceSnapshot>
{
    private readonly IPerformanceSampler _sampler;

    public TakePerformanceSnapshotQueryHandler(IPerformanceSampler sampler) => _sampler = sampler;

    public Task<PerformanceSnapshot> HandleAsync(TakePerformanceSnapshotQuery query, CancellationToken ct = default)
        => _sampler.SampleAsync(ct);
}
