using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Application.Diagnostics;

/// <summary>
/// Orquestra o diagnóstico: coleta hardware, anticheats ativos, regras do repositório,
/// despacha para os <see cref="IRuleDetector"/>s corretos e aplica gating por
/// anticheat e versão do Windows.
/// </summary>
public sealed class RunFullDiagnosticQueryHandler : IQueryHandler<RunFullDiagnosticQuery, DiagnosticReport>
{
    private readonly IHardwareInspector _hardwareInspector;
    private readonly IAntiCheatDetector _antiCheatDetector;
    private readonly IRuleRepository _ruleRepository;
    private readonly IReadOnlyDictionary<string, IRuleDetector> _detectorsByRuleId;
    private readonly ILogger<RunFullDiagnosticQueryHandler> _logger;

    public RunFullDiagnosticQueryHandler(
        IHardwareInspector hardwareInspector,
        IAntiCheatDetector antiCheatDetector,
        IRuleRepository ruleRepository,
        IEnumerable<IRuleDetector> detectors,
        ILogger<RunFullDiagnosticQueryHandler> logger)
    {
        _hardwareInspector = hardwareInspector ?? throw new ArgumentNullException(nameof(hardwareInspector));
        _antiCheatDetector = antiCheatDetector ?? throw new ArgumentNullException(nameof(antiCheatDetector));
        _ruleRepository = ruleRepository ?? throw new ArgumentNullException(nameof(ruleRepository));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        ArgumentNullException.ThrowIfNull(detectors);
        _detectorsByRuleId = detectors.ToDictionary(d => d.RuleId, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<DiagnosticReport> HandleAsync(RunFullDiagnosticQuery query, CancellationToken ct = default)
    {
        _logger.LogInformation("Iniciando diagnóstico completo");

        var hardware = await _hardwareInspector.GetProfileAsync(ct).ConfigureAwait(false);
        var runningAntiCheats = await _antiCheatDetector.DetectRunningAsync(ct).ConfigureAwait(false);
        var rules = await _ruleRepository.GetAllAsync(ct).ConfigureAwait(false);

        _logger.LogInformation(
            "Diagnóstico: {HwCpu} / {HwGpu} / Win build {Build} / {AcCount} anticheat(s) ativos / {RuleCount} regras",
            hardware.Cpu.Name, hardware.Gpu.Name, hardware.Windows.BuildNumber,
            runningAntiCheats.Count, rules.Count);

        var findings = new List<DiagnosticFinding>(rules.Count);
        foreach (var rule in rules)
        {
            ct.ThrowIfCancellationRequested();

            if (!rule.IsCompatibleWithBuild(hardware.Windows.BuildNumber))
            {
                findings.Add(new DiagnosticFinding(
                    rule,
                    DetectionState.NotApplicable,
                    reason: $"Requer build >= {rule.MinWindowsBuild}"));
                continue;
            }

            var blockingAc = runningAntiCheats.FirstOrDefault(ac => !rule.IsAntiCheatCompatible(ac));
            if (blockingAc != AntiCheatType.None)
            {
                findings.Add(new DiagnosticFinding(
                    rule,
                    DetectionState.BlockedByAntiCheat,
                    reason: $"Bloqueada por {blockingAc}"));
                continue;
            }

            if (!_detectorsByRuleId.TryGetValue(rule.Id, out var detector))
            {
                _logger.LogWarning("Regra {RuleId} sem detector registrado", rule.Id);
                findings.Add(new DiagnosticFinding(rule, DetectionState.Unknown, reason: "Sem detector registrado"));
                continue;
            }

            try
            {
                var finding = await detector.InspectAsync(rule, hardware, ct).ConfigureAwait(false);
                findings.Add(finding);
            }
#pragma warning disable CA1031
            catch (Exception ex)
#pragma warning restore CA1031
            {
                _logger.LogError(ex, "Falha ao inspecionar regra {RuleId}", rule.Id);
                findings.Add(new DiagnosticFinding(rule, DetectionState.Unknown, reason: ex.Message));
            }
        }

        return new DiagnosticReport(hardware, runningAntiCheats, findings);
    }
}
