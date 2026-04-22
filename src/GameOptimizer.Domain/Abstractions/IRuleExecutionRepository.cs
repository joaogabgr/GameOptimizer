using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Domain.Abstractions;

/// <summary>
/// Persistência de histórico de execuções (para rollback e auditoria).
/// </summary>
public interface IRuleExecutionRepository
{
    Task AddAsync(RuleExecution execution, CancellationToken ct = default);

    Task<RuleExecution?> GetLastSuccessfulAsync(string ruleId, CancellationToken ct = default);

    Task<IReadOnlyList<RuleExecution>> GetHistoryAsync(int limit = 50, CancellationToken ct = default);

    /// <summary>
    /// Execuções bem-sucedidas não-revert de uma sessão específica (mais recentes primeiro).
    /// Retorna lista vazia se a sessão não existe ou não teve execuções.
    /// </summary>
    Task<IReadOnlyList<RuleExecution>> GetSessionExecutionsAsync(Guid sessionId, CancellationToken ct = default);

    /// <summary>Retorna o SessionId da execução mais recente, ou null.</summary>
    Task<Guid?> GetLastSessionIdAsync(CancellationToken ct = default);
}
