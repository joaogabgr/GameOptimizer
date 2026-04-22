using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Alerta (read-only) quando a RAM está configurada abaixo da velocidade suportada.
/// Não aplica nada — ação é no BIOS.
/// </summary>
public sealed class XmpDetector : IRuleDetector
{
    public string RuleId => "detect_xmp_disabled";

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var memory = hardware.Memory;
        if (memory.MaxSpeedMhz == 0 || memory.ConfiguredSpeedMhz == 0)
        {
            return Task.FromResult(new DiagnosticFinding(
                rule, DetectionState.Unknown,
                reason: "Velocidade da RAM não reportada pelo WMI"));
        }

        if (!memory.LikelyXmpDisabled)
        {
            return Task.FromResult(new DiagnosticFinding(
                rule, DetectionState.Optimal,
                currentValue: $"{memory.ConfiguredSpeedMhz} MHz (== suportado)"));
        }

        return Task.FromResult(new DiagnosticFinding(
            rule, DetectionState.Recommended,
            currentValue: $"{memory.ConfiguredSpeedMhz} MHz",
            desiredValue: $"{memory.MaxSpeedMhz} MHz",
            reason: "Ativar XMP/EXPO/DOCP no BIOS — ganho potencial alto"));
    }
}
