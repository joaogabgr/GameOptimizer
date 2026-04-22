namespace GameOptimizer.Domain.Enums;

/// <summary>
/// Estado de uma regra após diagnóstico.
/// </summary>
public enum DetectionState
{
    /// <summary>A regra já está aplicada no sistema.</summary>
    Optimal,
    /// <summary>A regra pode ser aplicada e traz ganho.</summary>
    Recommended,
    /// <summary>A regra não é aplicável a este hardware/contexto.</summary>
    NotApplicable,
    /// <summary>A regra está bloqueada por anticheat ativo.</summary>
    BlockedByAntiCheat,
    /// <summary>Não foi possível determinar o estado.</summary>
    Unknown,
}
