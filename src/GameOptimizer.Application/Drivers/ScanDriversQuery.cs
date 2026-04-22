using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Application.Drivers;

public sealed record ScanDriversQuery : IQuery<IReadOnlyList<InstalledDriver>>;

public sealed class ScanDriversQueryHandler : IQueryHandler<ScanDriversQuery, IReadOnlyList<InstalledDriver>>
{
    private readonly IDriverEnumerator _enumerator;

    public ScanDriversQueryHandler(IDriverEnumerator enumerator) => _enumerator = enumerator;

    public Task<IReadOnlyList<InstalledDriver>> HandleAsync(ScanDriversQuery query, CancellationToken ct = default)
        => _enumerator.EnumerateAsync(ct);
}
