using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Domain.Abstractions;

/// <summary>
/// Variante detalhada de <see cref="IAntiCheatDetector"/> que retorna evidências
/// (processos e drivers matched) além do tipo detectado.
/// </summary>
public interface IAntiCheatDetailedDetector
{
    Task<IReadOnlyList<AntiCheatDetection>> DetectDetailedAsync(CancellationToken ct = default);
}
