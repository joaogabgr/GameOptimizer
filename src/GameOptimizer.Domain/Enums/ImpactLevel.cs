namespace GameOptimizer.Domain.Enums;

/// <summary>
/// Impacto esperado de uma regra no desempenho.
/// Placebo nunca é oferecido ao usuário — existe apenas para marcar regras rejeitadas.
/// </summary>
public enum ImpactLevel
{
    Placebo = 0,
    Low = 1,
    Medium = 2,
    MediumHigh = 3,
    High = 4,
    Variable = 5,
}
