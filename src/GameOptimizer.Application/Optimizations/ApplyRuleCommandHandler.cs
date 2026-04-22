using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Application.Optimizations;

/// <summary>
/// Pipeline de aplicação de regra (Sprint 2):
/// 1. Resolve regra no repositório.
/// 2. Valida gating (anticheat, Windows build).
/// 3. Cria ponto de restauração.
/// 4. Captura snapshot anterior via applier.
/// 5. Aplica.
/// 6. Persiste execução (para rollback).
/// </summary>
public sealed class ApplyRuleCommandHandler : ICommandHandler<ApplyRuleCommand, ApplyRuleResult>
{
    private readonly IRuleRepository _rules;
    private readonly IReadOnlyDictionary<string, IRuleApplier> _appliersByRuleId;
    private readonly IAntiCheatDetector _antiCheatDetector;
    private readonly IHardwareInspector _hardwareInspector;
    private readonly ISystemRestoreService _restore;
    private readonly IRuleExecutionRepository _executions;
    private readonly ILogger<ApplyRuleCommandHandler> _logger;

    public ApplyRuleCommandHandler(
        IRuleRepository rules,
        IEnumerable<IRuleApplier> appliers,
        IAntiCheatDetector antiCheatDetector,
        IHardwareInspector hardwareInspector,
        ISystemRestoreService restore,
        IRuleExecutionRepository executions,
        ILogger<ApplyRuleCommandHandler> logger)
    {
        _rules = rules;
        _antiCheatDetector = antiCheatDetector;
        _hardwareInspector = hardwareInspector;
        _restore = restore;
        _executions = executions;
        _logger = logger;
        ArgumentNullException.ThrowIfNull(appliers);
        _appliersByRuleId = appliers.ToDictionary(a => a.RuleId, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<ApplyRuleResult> HandleAsync(ApplyRuleCommand command, CancellationToken ct = default)
    {
        var rule = await _rules.GetByIdAsync(command.RuleId, ct).ConfigureAwait(false);
        if (rule is null)
        {
            return new ApplyRuleResult(false, null, $"Regra '{command.RuleId}' não encontrada.");
        }

        var hardware = await _hardwareInspector.GetProfileAsync(ct).ConfigureAwait(false);
        if (!rule.IsCompatibleWithBuild(hardware.Windows.BuildNumber))
        {
            return new ApplyRuleResult(false, null, $"Incompatível com build {hardware.Windows.BuildNumber}.");
        }

        var runningAc = await _antiCheatDetector.DetectRunningAsync(ct).ConfigureAwait(false);
        var blocker = runningAc.FirstOrDefault(ac => !rule.IsAntiCheatCompatible(ac));
        if (blocker != AntiCheatType.None)
        {
            return new ApplyRuleResult(false, null, $"Bloqueada por anticheat ativo: {blocker}.");
        }

        if (!_appliersByRuleId.TryGetValue(rule.Id, out var applier))
        {
            return new ApplyRuleResult(false, null, $"Sem applier registrado para '{rule.Id}'.");
        }

        string? restorePoint = null;
        if (!command.SkipRestorePoint)
        {
            restorePoint = await _restore
                .CreateRestorePointAsync($"GameOptimizer: {rule.Id}", ct)
                .ConfigureAwait(false);
        }

        string snapshot;
        try
        {
            snapshot = await applier.CaptureSnapshotAsync(rule, ct).ConfigureAwait(false);
            await applier.ApplyAsync(rule, ct).ConfigureAwait(false);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _logger.LogError(ex, "Falha ao aplicar {RuleId}", rule.Id);
            await _executions.AddAsync(RuleExecution.Failed(rule.Id, ex.Message), ct).ConfigureAwait(false);
            return new ApplyRuleResult(false, restorePoint, ex.Message);
        }

        await _executions
            .AddAsync(RuleExecution.Successful(rule.Id, snapshot, restorePoint), ct)
            .ConfigureAwait(false);

        _logger.LogInformation("Regra {RuleId} aplicada com sucesso", rule.Id);
        return new ApplyRuleResult(true, restorePoint, null);
    }
}
