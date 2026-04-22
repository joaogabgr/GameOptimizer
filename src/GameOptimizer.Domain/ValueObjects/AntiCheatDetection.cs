using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Domain.ValueObjects;

/// <summary>
/// Detalhe de uma detecção de anticheat: o que foi encontrado e por qual evidência.
/// </summary>
public sealed record AntiCheatDetection(
    AntiCheatType Type,
    string DisplayName,
    bool KernelLevel,
    IReadOnlyList<string> MatchedProcesses,
    IReadOnlyList<string> MatchedDrivers,
    string Notes);
