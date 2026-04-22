using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Domain.Abstractions;

/// <summary>
/// Acesso ao catálogo de regras. Implementações podem carregar de JSON, DB, remoto.
/// </summary>
public interface IRuleRepository
{
    Task<IReadOnlyList<OptimizationRule>> GetAllAsync(CancellationToken ct = default);

    Task<OptimizationRule?> GetByIdAsync(string id, CancellationToken ct = default);
}
