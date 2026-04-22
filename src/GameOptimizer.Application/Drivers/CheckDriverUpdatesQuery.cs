using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Application.Drivers;

public sealed record CheckDriverUpdatesQuery : IQuery<DriverUpdateReport>;

public sealed record DriverUpdateReport(
    IReadOnlyList<DriverUpdateCorrelator.CorrelatedDriver> Rows,
    IReadOnlyList<string> SourceErrors);

public sealed class CheckDriverUpdatesQueryHandler
    : IQueryHandler<CheckDriverUpdatesQuery, DriverUpdateReport>
{
    private readonly IDriverEnumerator _enumerator;
    private readonly IEnumerable<IDriverUpdateSource> _sources;

    public CheckDriverUpdatesQueryHandler(
        IDriverEnumerator enumerator,
        IEnumerable<IDriverUpdateSource> sources)
    {
        _enumerator = enumerator;
        _sources = sources;
    }

    public async Task<DriverUpdateReport> HandleAsync(CheckDriverUpdatesQuery query, CancellationToken ct = default)
    {
        var installed = await _enumerator.EnumerateAsync(ct).ConfigureAwait(false);

        var all = new List<AvailableDriverUpdate>();
        var errors = new List<string>();
        foreach (var src in _sources)
        {
            try
            {
                var results = await src.CheckAsync(installed, ct).ConfigureAwait(false);
                all.AddRange(results);
            }
#pragma warning disable CA1031
            catch (Exception ex)
#pragma warning restore CA1031
            {
                errors.Add($"{src.Name}: {ex.Message}");
            }
        }

        var correlated = DriverUpdateCorrelator.Correlate(installed, all);
        return new DriverUpdateReport(correlated, errors);
    }
}
