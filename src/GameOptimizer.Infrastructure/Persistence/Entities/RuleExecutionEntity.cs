namespace GameOptimizer.Infrastructure.Persistence.Entities;

/// <summary>
/// Entidade EF Core espelhando <see cref="Domain.Entities.RuleExecution"/>.
/// Adiciona <see cref="SessionId"/> para agrupar execuções da mesma execução do app
/// (permite "rollback de sessão" — desfazer tudo de uma execução).
/// </summary>
public sealed class RuleExecutionEntity
{
    public Guid Id { get; set; }
    public string RuleId { get; set; } = string.Empty;
    public DateTimeOffset ExecutedAt { get; set; }
    public bool Success { get; set; }
    public bool WasRevert { get; set; }
    public string? PreviousStateJson { get; set; }
    public string? ErrorMessage { get; set; }
    public string? SystemRestorePointSequence { get; set; }
    public Guid? SessionId { get; set; }
}
