using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Domain.Abstractions;

/// <summary>
/// Detector polimórfico por regra. Cada regra de primeira classe no MVP tem
/// um <see cref="IRuleDetector"/> associado que inspeciona o sistema e diz
/// se a regra deve ser recomendada.
/// </summary>
public interface IRuleDetector
{
    /// <summary>Id da regra que este detector cobre.</summary>
    string RuleId { get; }

    Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default);
}
