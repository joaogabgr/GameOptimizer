using GameOptimizer.Application.Abstractions;

namespace GameOptimizer.Application.Optimizations;

/// <summary>
/// Reverte a última aplicação bem-sucedida de uma regra (ou a última de qualquer regra se RuleId = null).
/// </summary>
public sealed record RevertRuleCommand(string? RuleId) : ICommand<RevertRuleResult>;

public sealed record RevertRuleResult(bool Success, string? RuleId, string? ErrorMessage);
