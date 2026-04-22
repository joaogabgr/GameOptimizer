namespace GameOptimizer.Domain.Entities;

/// <summary>
/// Registro histórico de aplicação (ou reversão) de uma regra.
/// Armazena snapshot para rollback granular.
/// </summary>
public sealed class RuleExecution
{
    public Guid Id { get; }

    public string RuleId { get; }

    public DateTimeOffset ExecutedAt { get; }

    public bool Success { get; }

    public bool WasRevert { get; }

    /// <summary>Snapshot do estado anterior (JSON), usado para reverter.</summary>
    public string? PreviousStateJson { get; }

    public string? ErrorMessage { get; }

    public string? SystemRestorePointSequence { get; }

    public RuleExecution(
        Guid id,
        string ruleId,
        DateTimeOffset executedAt,
        bool success,
        bool wasRevert,
        string? previousStateJson,
        string? errorMessage,
        string? systemRestorePointSequence)
    {
        if (string.IsNullOrWhiteSpace(ruleId))
        {
            throw new ArgumentException("RuleId é obrigatório.", nameof(ruleId));
        }

        Id = id;
        RuleId = ruleId;
        ExecutedAt = executedAt;
        Success = success;
        WasRevert = wasRevert;
        PreviousStateJson = previousStateJson;
        ErrorMessage = errorMessage;
        SystemRestorePointSequence = systemRestorePointSequence;
    }

    public static RuleExecution Successful(string ruleId, string? previousStateJson, string? restorePointSeq)
        => new(Guid.NewGuid(), ruleId, DateTimeOffset.UtcNow, success: true, wasRevert: false, previousStateJson, null, restorePointSeq);

    public static RuleExecution Failed(string ruleId, string error)
        => new(Guid.NewGuid(), ruleId, DateTimeOffset.UtcNow, success: false, wasRevert: false, null, error, null);
}
