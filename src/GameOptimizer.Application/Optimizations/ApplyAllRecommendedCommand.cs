using GameOptimizer.Application.Abstractions;
using GameOptimizer.Application.Diagnostics;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Application.Optimizations;

/// <summary>
/// Aplica todas as regras recomendadas em lote, filtrando por nível de risco.
///
/// <para>Default: só aplica regras com <see cref="RiskLevel.Safe"/>. Se
/// <see cref="IncludeModerate"/> for true, também inclui <see cref="RiskLevel.Moderate"/>.</para>
///
/// <para>Aplica em ordem de impacto desc → risco asc (itens seguros de alto
/// impacto primeiro). Para em bloqueios de anticheat/admin — não explode.</para>
/// </summary>
public sealed record ApplyAllRecommendedCommand(
    bool IncludeModerate = true,
    bool SkipRestorePoint = false) : ICommand<ApplyAllRecommendedResult>;

public sealed record ApplyAllRecommendedResult(
    int TotalCandidates,
    int Applied,
    int Skipped,
    IReadOnlyList<string> FailedRuleIds);

public sealed class ApplyAllRecommendedCommandHandler
    : ICommandHandler<ApplyAllRecommendedCommand, ApplyAllRecommendedResult>
{
    private readonly IQueryHandler<RunFullDiagnosticQuery, DiagnosticReport> _diagnostic;
    private readonly ICommandHandler<ApplyRuleCommand, ApplyRuleResult> _apply;
    private readonly IEnumerable<IRuleApplier> _appliers;
    private readonly ILogger<ApplyAllRecommendedCommandHandler> _logger;

    public ApplyAllRecommendedCommandHandler(
        IQueryHandler<RunFullDiagnosticQuery, DiagnosticReport> diagnostic,
        ICommandHandler<ApplyRuleCommand, ApplyRuleResult> apply,
        IEnumerable<IRuleApplier> appliers,
        ILogger<ApplyAllRecommendedCommandHandler> logger)
    {
        _diagnostic = diagnostic;
        _apply = apply;
        _appliers = appliers;
        _logger = logger;
    }

    public async Task<ApplyAllRecommendedResult> HandleAsync(
        ApplyAllRecommendedCommand command, CancellationToken ct = default)
    {
        var report = await _diagnostic.HandleAsync(new RunFullDiagnosticQuery(), ct).ConfigureAwait(false);

        var maxRisk = command.IncludeModerate ? RiskLevel.Moderate : RiskLevel.Safe;
        var informationalIds = _appliers
            .Where(a => a.IsInformational)
            .Select(a => a.RuleId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var candidates = report.Findings
            .Where(f => f.State == DetectionState.Recommended && f.Rule.Risk <= maxRisk)
            .Where(f => !informationalIds.Contains(f.Rule.Id))
            .OrderByDescending(f => f.Rule.Impact)
            .ThenBy(f => f.Rule.Risk)
            .Select(f => f.Rule)
            .ToList();

        var failed = new List<string>();
        var applied = 0;
        foreach (var rule in candidates)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var result = await _apply
                    .HandleAsync(new ApplyRuleCommand(rule.Id, command.SkipRestorePoint), ct)
                    .ConfigureAwait(false);
                if (result.Success)
                {
                    applied++;
                    _logger.LogInformation("Aplicada {RuleId}", rule.Id);
                }
                else
                {
                    failed.Add($"{rule.Id}: {result.ErrorMessage}");
                }
            }
#pragma warning disable CA1031
            catch (Exception ex)
#pragma warning restore CA1031
            {
                failed.Add($"{rule.Id}: {ex.Message}");
                _logger.LogError(ex, "Falha em batch apply de {RuleId}", rule.Id);
            }
        }

        return new ApplyAllRecommendedResult(
            TotalCandidates: candidates.Count,
            Applied: applied,
            Skipped: candidates.Count - applied - failed.Count,
            FailedRuleIds: failed);
    }
}
