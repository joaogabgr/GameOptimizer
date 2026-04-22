using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace GameOptimizer.Infrastructure.Persistence;

/// <summary>
/// Implementação EF Core do <see cref="IRuleExecutionRepository"/>. Grava sempre
/// com <see cref="SessionContext.SessionId"/> atual para permitir rollback de sessão.
/// </summary>
public sealed class EfRuleExecutionRepository : IRuleExecutionRepository
{
    private readonly IDbContextFactory<GameOptimizerDbContext> _factory;
    private readonly SessionContext _session;

    public EfRuleExecutionRepository(
        IDbContextFactory<GameOptimizerDbContext> factory,
        SessionContext session)
    {
        _factory = factory;
        _session = session;
    }

    public async Task AddAsync(RuleExecution execution, CancellationToken ct = default)
    {
        await using var ctx = await _factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        ctx.RuleExecutions.Add(ToEntity(execution, _session.SessionId));
        await ctx.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    public async Task<RuleExecution?> GetLastSuccessfulAsync(string ruleId, CancellationToken ct = default)
    {
        await using var ctx = await _factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var entity = await ctx.RuleExecutions
            .AsNoTracking()
            .Where(e => e.RuleId == ruleId && e.Success && !e.WasRevert)
            .OrderByDescending(e => e.ExecutedAt)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
        return entity is null ? null : ToDomain(entity);
    }

    public async Task<IReadOnlyList<RuleExecution>> GetHistoryAsync(int limit = 50, CancellationToken ct = default)
    {
        await using var ctx = await _factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var entities = await ctx.RuleExecutions
            .AsNoTracking()
            .OrderByDescending(e => e.ExecutedAt)
            .Take(limit)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return entities.Select(ToDomain).ToList();
    }

    /// <summary>
    /// Lista execuções bem-sucedidas (não-revert) de uma sessão específica, mais recentes primeiro.
    /// Usado pelo <c>RollbackSessionCommand</c>.
    /// </summary>
    public async Task<IReadOnlyList<RuleExecution>> GetSessionExecutionsAsync(Guid sessionId, CancellationToken ct = default)
    {
        await using var ctx = await _factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var entities = await ctx.RuleExecutions
            .AsNoTracking()
            .Where(e => e.SessionId == sessionId && e.Success && !e.WasRevert)
            .OrderByDescending(e => e.ExecutedAt)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return entities.Select(ToDomain).ToList();
    }

    public async Task<Guid?> GetLastSessionIdAsync(CancellationToken ct = default)
    {
        await using var ctx = await _factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        return await ctx.RuleExecutions
            .AsNoTracking()
            .Where(e => e.SessionId != null)
            .OrderByDescending(e => e.ExecutedAt)
            .Select(e => e.SessionId)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
    }

    private static RuleExecutionEntity ToEntity(RuleExecution e, Guid sessionId) => new()
    {
        Id = e.Id,
        RuleId = e.RuleId,
        ExecutedAt = e.ExecutedAt,
        Success = e.Success,
        WasRevert = e.WasRevert,
        PreviousStateJson = e.PreviousStateJson,
        ErrorMessage = e.ErrorMessage,
        SystemRestorePointSequence = e.SystemRestorePointSequence,
        SessionId = sessionId,
    };

    private static RuleExecution ToDomain(RuleExecutionEntity e) => new(
        e.Id, e.RuleId, e.ExecutedAt, e.Success, e.WasRevert,
        e.PreviousStateJson, e.ErrorMessage, e.SystemRestorePointSequence);
}
