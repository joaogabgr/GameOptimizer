using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Domain.Entities;

/// <summary>
/// Resultado do diagnóstico para uma regra específica.
/// Traz o estado atual do sistema em relação ao estado desejado pela regra.
/// </summary>
public sealed class DiagnosticFinding
{
    public OptimizationRule Rule { get; }

    public DetectionState State { get; }

    /// <summary>Valor atual encontrado (legível para humanos).</summary>
    public string? CurrentValue { get; }

    /// <summary>Valor desejado pela regra.</summary>
    public string? DesiredValue { get; }

    /// <summary>Justificativa quando NotApplicable ou BlockedByAntiCheat.</summary>
    public string? Reason { get; }

    public DiagnosticFinding(
        OptimizationRule rule,
        DetectionState state,
        string? currentValue = null,
        string? desiredValue = null,
        string? reason = null)
    {
        Rule = rule ?? throw new ArgumentNullException(nameof(rule));
        State = state;
        CurrentValue = currentValue;
        DesiredValue = desiredValue;
        Reason = reason;
    }
}
