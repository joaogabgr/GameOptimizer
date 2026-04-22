using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Domain.ValueObjects;

/// <summary>
/// Resultado da detecção de um jogo no sistema — usado antes da aplicação de tweaks.
/// </summary>
public sealed record DetectedGame(
    string ProfileId,
    string DisplayName,
    GameStoreVendor Vendor,
    string? InstallPath,
    IReadOnlyList<string> ExecutablePaths,
    IReadOnlyList<string> ConfigFilePaths);

/// <summary>
/// Representa um único setting (linha de config) analisado num jogo.
/// </summary>
public sealed record GameTweak(
    string Key,
    string? CurrentValue,
    string RecommendedValue,
    string Rationale)
{
    /// <summary>True quando o valor atual já é o recomendado.</summary>
    public bool IsAlreadyOptimal =>
        string.Equals(CurrentValue, RecommendedValue, StringComparison.OrdinalIgnoreCase);
}
