using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Application.Bloatware;

public sealed record ListBloatwareQuery : IQuery<IReadOnlyList<BloatwarePackage>>;

public sealed class ListBloatwareQueryHandler : IQueryHandler<ListBloatwareQuery, IReadOnlyList<BloatwarePackage>>
{
    private readonly IBloatwareScanner _scanner;

    public ListBloatwareQueryHandler(IBloatwareScanner scanner) => _scanner = scanner;

    public Task<IReadOnlyList<BloatwarePackage>> HandleAsync(ListBloatwareQuery query, CancellationToken ct = default)
        => _scanner.ScanAsync(ct);
}
