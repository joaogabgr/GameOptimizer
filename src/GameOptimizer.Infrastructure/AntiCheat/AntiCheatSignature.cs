using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Infrastructure.AntiCheat;

/// <summary>
/// Assinatura de um anticheat: lista de processos e drivers kernel conhecidos.
/// Carregada de <c>AntiCheatSignatures.json</c> embedido.
/// </summary>
public sealed record AntiCheatSignature(
    AntiCheatType Type,
    string DisplayName,
    bool KernelLevel,
    IReadOnlyList<string> Games,
    IReadOnlyList<string> Processes,
    IReadOnlyList<string> Drivers,
    string Notes);
