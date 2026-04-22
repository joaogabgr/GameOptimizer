using GameOptimizer.Application.Abstractions;

namespace GameOptimizer.Application.Optimizations;

/// <summary>
/// Aplica uma regra identificada pelo Id. Sprint 2.
/// </summary>
public sealed record ApplyRuleCommand(string RuleId, bool SkipRestorePoint = false) : ICommand<ApplyRuleResult>;

public sealed record ApplyRuleResult(
    bool Success,
    string? RestorePointSequence,
    string? ErrorMessage);
