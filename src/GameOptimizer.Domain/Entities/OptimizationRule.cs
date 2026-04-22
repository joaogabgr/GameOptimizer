using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Domain.Entities;

/// <summary>
/// Descreve uma otimização que pode ser aplicada ao sistema.
/// É uma entidade de domínio imutável após construção — mudanças geram nova versão.
/// </summary>
public sealed class OptimizationRule
{
    /// <summary>Identificador técnico estável (ex.: <c>disable_nagle</c>).</summary>
    public string Id { get; }

    /// <summary>Nome humano curto.</summary>
    public string Name { get; }

    public string Description { get; }

    public RuleCategory Category { get; }

    public ImpactLevel Impact { get; }

    public RiskLevel Risk { get; }

    public bool Reversible { get; }

    public bool RequiresReboot { get; }

    public bool RequiresAdmin { get; }

    /// <summary>
    /// Lista de anticheats em que a regra é segura. Se o anticheat ativo
    /// não está na lista, a regra é gateada.
    /// </summary>
    public IReadOnlyCollection<AntiCheatType> AntiCheatSafeFor { get; }

    /// <summary>Build mínimo do Windows. 0 = sem restrição.</summary>
    public int MinWindowsBuild { get; }

    public OptimizationRule(
        string id,
        string name,
        string description,
        RuleCategory category,
        ImpactLevel impact,
        RiskLevel risk,
        bool reversible,
        bool requiresReboot,
        bool requiresAdmin,
        IEnumerable<AntiCheatType> antiCheatSafeFor,
        int minWindowsBuild = 0)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Id não pode ser vazio.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Name não pode ser vazio.", nameof(name));
        }

        if (impact == ImpactLevel.Placebo)
        {
            throw new ArgumentException("Regras placebo não devem ser criadas.", nameof(impact));
        }

        Id = id;
        Name = name;
        Description = description ?? string.Empty;
        Category = category;
        Impact = impact;
        Risk = risk;
        Reversible = reversible;
        RequiresReboot = requiresReboot;
        RequiresAdmin = requiresAdmin;
        AntiCheatSafeFor = antiCheatSafeFor?.ToList() ?? new List<AntiCheatType>();
        MinWindowsBuild = minWindowsBuild;
    }

    /// <summary>
    /// Avalia se a regra pode ser aplicada dado o anticheat ativo.
    /// <see cref="AntiCheatType.None"/> sempre passa.
    /// </summary>
    public bool IsAntiCheatCompatible(AntiCheatType runningAntiCheat)
    {
        if (runningAntiCheat == AntiCheatType.None)
        {
            return true;
        }

        return AntiCheatSafeFor.Contains(runningAntiCheat);
    }

    /// <summary>
    /// Avalia se a regra é compatível com a versão do Windows.
    /// </summary>
    public bool IsCompatibleWithBuild(int windowsBuild)
        => MinWindowsBuild == 0 || windowsBuild >= MinWindowsBuild;
}
