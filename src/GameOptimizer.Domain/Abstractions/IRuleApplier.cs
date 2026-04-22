using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Domain.Abstractions;

/// <summary>
/// Aplicador de regra. Sprint 2+.
/// </summary>
public interface IRuleApplier
{
    string RuleId { get; }

    /// <summary>
    /// true quando a regra é apenas um alerta para o usuário agir manualmente
    /// (ex.: abrir painel da NVIDIA, habilitar XMP na BIOS). Nesses casos o
    /// <see cref="ApplyAsync"/> é um no-op — tais regras não devem ser contadas
    /// no "Otimizar Tudo" nem aplicadas em lote.
    /// </summary>
    bool IsInformational => false;

    /// <summary>
    /// Captura estado anterior e retorna JSON para possível rollback.
    /// </summary>
    Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default);

    Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default);

    Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default);
}
