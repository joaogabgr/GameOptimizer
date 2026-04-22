using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Application.Telemetry;

public sealed record DiscoverMtuQuery : IQuery<IReadOnlyList<MtuInfo>>;

public sealed class DiscoverMtuQueryHandler : IQueryHandler<DiscoverMtuQuery, IReadOnlyList<MtuInfo>>
{
    private readonly IMtuDiscovery _discovery;

    public DiscoverMtuQueryHandler(IMtuDiscovery discovery) => _discovery = discovery;

    public Task<IReadOnlyList<MtuInfo>> HandleAsync(DiscoverMtuQuery query, CancellationToken ct = default)
        => _discovery.DiscoverAsync(ct);
}
