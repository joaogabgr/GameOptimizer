using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Applier no-op para regras que são apenas alertas (ex.: XMP desabilitado,
/// limpeza de startup — que exige interação do usuário pra escolher o que manter).
/// Apply simplesmente não faz nada e o caller exibe o aviso.
/// </summary>
public sealed class ReadOnlyAlertApplier : IRuleApplier
{
    public string RuleId { get; }

    public bool IsInformational => true;

    public ReadOnlyAlertApplier(string ruleId) => RuleId = ruleId;

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
        => Task.FromResult("{}");

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
        => Task.CompletedTask;
}
