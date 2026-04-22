using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Application.History;

/// <summary>
/// Reverte todas as execuções bem-sucedidas de uma sessão, em ordem reversa.
/// Suporta regras de SO (via <see cref="IRuleApplier"/>) e tweaks de jogos
/// (ruleId prefixado com <c>game:</c>, via <see cref="IGameProfile"/>).
/// Se <see cref="SessionId"/> for null, reverte a última sessão registrada.
/// </summary>
public sealed record RollbackSessionCommand(Guid? SessionId) : ICommand<RollbackSessionResult>;

public sealed record RollbackSessionResult(
    bool Success,
    Guid? SessionId,
    int RevertedCount,
    IReadOnlyList<string> Failures,
    string? ErrorMessage);

public sealed class RollbackSessionCommandHandler : ICommandHandler<RollbackSessionCommand, RollbackSessionResult>
{
    private readonly IRuleRepository _rules;
    private readonly IRuleExecutionRepository _executions;
    private readonly IReadOnlyDictionary<string, IRuleApplier> _appliers;
    private readonly IEnumerable<IGameProfile> _profiles;
    private readonly ILogger<RollbackSessionCommandHandler> _logger;

    public RollbackSessionCommandHandler(
        IRuleRepository rules,
        IRuleExecutionRepository executions,
        IEnumerable<IRuleApplier> appliers,
        IEnumerable<IGameProfile> profiles,
        ILogger<RollbackSessionCommandHandler> logger)
    {
        _rules = rules;
        _executions = executions;
        _appliers = appliers.ToDictionary(a => a.RuleId, StringComparer.OrdinalIgnoreCase);
        _profiles = profiles;
        _logger = logger;
    }

    public async Task<RollbackSessionResult> HandleAsync(RollbackSessionCommand command, CancellationToken ct = default)
    {
        var sessionId = command.SessionId;
        if (sessionId is null)
        {
            sessionId = await _executions.GetLastSessionIdAsync(ct).ConfigureAwait(false);
            if (sessionId is null)
            {
                return new RollbackSessionResult(false, null, 0, Array.Empty<string>(),
                    "Nenhuma sessão encontrada no histórico.");
            }
        }

        var items = await _executions.GetSessionExecutionsAsync(sessionId.Value, ct).ConfigureAwait(false);
        if (items.Count == 0)
        {
            return new RollbackSessionResult(false, sessionId, 0, Array.Empty<string>(),
                $"Sessão {sessionId} não tem execuções reversíveis.");
        }

        var reverted = 0;
        var failures = new List<string>();
        foreach (var exec in items)
        {
            try
            {
                await RevertOneAsync(exec, ct).ConfigureAwait(false);
                reverted++;
                await _executions.AddAsync(
                    new RuleExecution(
                        Guid.NewGuid(), exec.RuleId, DateTimeOffset.UtcNow,
                        true, wasRevert: true, null, null, null),
                    ct).ConfigureAwait(false);
            }
#pragma warning disable CA1031
            catch (Exception ex)
#pragma warning restore CA1031
            {
                _logger.LogError(ex, "Falha ao reverter {RuleId} da sessão {SessionId}", exec.RuleId, sessionId);
                failures.Add($"{exec.RuleId}: {ex.Message}");
            }
        }

        return new RollbackSessionResult(
            failures.Count == 0, sessionId, reverted, failures,
            failures.Count == 0 ? null : $"{failures.Count} falha(s)");
    }

    private async Task RevertOneAsync(RuleExecution exec, CancellationToken ct)
    {
        var snapshot = exec.PreviousStateJson ?? "{}";

        if (exec.RuleId.StartsWith("game:", StringComparison.OrdinalIgnoreCase))
        {
            var profileId = exec.RuleId[5..];
            var profile = _profiles.FirstOrDefault(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase))
                          ?? throw new InvalidOperationException($"Game profile '{profileId}' não registrado.");
            var detected = await profile.DetectAsync(ct).ConfigureAwait(false)
                           ?? throw new InvalidOperationException($"Game '{profileId}' não está mais instalado.");
            await profile.RevertAsync(detected, snapshot, ct).ConfigureAwait(false);
            return;
        }

        if (!_appliers.TryGetValue(exec.RuleId, out var applier))
        {
            throw new InvalidOperationException($"Applier para '{exec.RuleId}' não registrado.");
        }
        var rule = await _rules.GetByIdAsync(exec.RuleId, ct).ConfigureAwait(false)
                   ?? throw new InvalidOperationException($"Regra '{exec.RuleId}' não existe mais no catálogo.");
        await applier.RevertAsync(rule, snapshot, ct).ConfigureAwait(false);
    }
}
