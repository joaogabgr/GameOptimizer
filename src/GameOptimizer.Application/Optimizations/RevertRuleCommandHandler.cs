using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Application.Optimizations;

public sealed class RevertRuleCommandHandler : ICommandHandler<RevertRuleCommand, RevertRuleResult>
{
    private readonly IRuleRepository _rules;
    private readonly IReadOnlyDictionary<string, IRuleApplier> _appliersByRuleId;
    private readonly IRuleExecutionRepository _executions;
    private readonly ILogger<RevertRuleCommandHandler> _logger;

    public RevertRuleCommandHandler(
        IRuleRepository rules,
        IEnumerable<IRuleApplier> appliers,
        IRuleExecutionRepository executions,
        ILogger<RevertRuleCommandHandler> logger)
    {
        _rules = rules;
        _executions = executions;
        _logger = logger;
        _appliersByRuleId = appliers.ToDictionary(a => a.RuleId, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<RevertRuleResult> HandleAsync(RevertRuleCommand command, CancellationToken ct = default)
    {
        string ruleId;
        RuleExecution? lastExec;

        if (!string.IsNullOrWhiteSpace(command.RuleId))
        {
            ruleId = command.RuleId;
            lastExec = await _executions.GetLastSuccessfulAsync(ruleId, ct).ConfigureAwait(false);
        }
        else
        {
            var history = await _executions.GetHistoryAsync(limit: 50, ct).ConfigureAwait(false);
            lastExec = history.FirstOrDefault(e => e.Success && !e.WasRevert);
            ruleId = lastExec?.RuleId ?? string.Empty;
        }

        if (lastExec is null)
        {
            return new RevertRuleResult(false, ruleId, "Nenhuma aplicação bem-sucedida encontrada para reverter.");
        }

        var rule = await _rules.GetByIdAsync(lastExec.RuleId, ct).ConfigureAwait(false);
        if (rule is null || !_appliersByRuleId.TryGetValue(lastExec.RuleId, out var applier))
        {
            return new RevertRuleResult(false, lastExec.RuleId, "Regra ou applier não encontrado.");
        }

        try
        {
            await applier.RevertAsync(rule, lastExec.PreviousStateJson ?? "{}", ct).ConfigureAwait(false);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _logger.LogError(ex, "Falha ao reverter {RuleId}", lastExec.RuleId);
            return new RevertRuleResult(false, lastExec.RuleId, ex.Message);
        }

        var revertExec = new RuleExecution(
            Guid.NewGuid(), lastExec.RuleId, DateTimeOffset.UtcNow,
            success: true, wasRevert: true,
            previousStateJson: null, errorMessage: null, systemRestorePointSequence: null);
        await _executions.AddAsync(revertExec, ct).ConfigureAwait(false);

        _logger.LogInformation("Regra {RuleId} revertida", lastExec.RuleId);
        return new RevertRuleResult(true, lastExec.RuleId, null);
    }
}
