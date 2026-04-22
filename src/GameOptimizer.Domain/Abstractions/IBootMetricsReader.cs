using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Domain.Abstractions;

/// <summary>
/// Lê telemetria histórica de inicializações do Windows.
/// Sprint 8.
/// </summary>
public interface IBootMetricsReader
{
    /// <summary>Últimas N inicializações, mais recentes primeiro.</summary>
    Task<IReadOnlyList<BootMetrics>> GetLastBootsAsync(int limit = 10, CancellationToken ct = default);
}
