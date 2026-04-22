using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Domain.Entities;

/// <summary>
/// Relatório completo de diagnóstico: perfil de hardware, anticheats detectados
/// e findings por regra.
/// </summary>
public sealed class DiagnosticReport
{
    public DateTimeOffset GeneratedAt { get; }

    public HardwareProfile Hardware { get; }

    public IReadOnlyCollection<AntiCheatType> RunningAntiCheats { get; }

    public IReadOnlyList<DiagnosticFinding> Findings { get; }

    public DiagnosticReport(
        HardwareProfile hardware,
        IEnumerable<AntiCheatType> runningAntiCheats,
        IEnumerable<DiagnosticFinding> findings,
        DateTimeOffset? generatedAt = null)
    {
        Hardware = hardware ?? throw new ArgumentNullException(nameof(hardware));
        RunningAntiCheats = runningAntiCheats?.ToList() ?? new List<AntiCheatType>();
        Findings = findings?.ToList() ?? new List<DiagnosticFinding>();
        GeneratedAt = generatedAt ?? DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Regras recomendadas, ordenadas por impacto desc e risco asc.
    /// </summary>
    public IEnumerable<DiagnosticFinding> Recommendations() =>
        Findings
            .Where(f => f.State == DetectionState.Recommended)
            .OrderByDescending(f => f.Rule.Impact)
            .ThenBy(f => f.Rule.Risk);
}
