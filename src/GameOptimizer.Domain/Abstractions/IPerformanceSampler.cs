using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Domain.Abstractions;

/// <summary>
/// Amostra contadores de desempenho em tempo real.
/// Sprint 8.
/// </summary>
public interface IPerformanceSampler : IDisposable
{
    /// <summary>Colhe uma única amostra instantânea.</summary>
    Task<PerformanceSnapshot> SampleAsync(CancellationToken ct = default);
}
