using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

[SupportedOSPlatform("windows")]
public sealed class GameModeDetector : IRuleDetector
{
    public string RuleId => "game_mode_on";

    private readonly IRegistryReader _reader;

    public GameModeDetector(IRegistryReader reader) => _reader = reader;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var autoEnabled = _reader.ReadDword(RegistryHive.CurrentUser,
            GameModeOnApplier.KeyPath, GameModeOnApplier.AutoEnabled);

        // Windows 10+ default é habilitado (1) se ausente.
        var isOn = autoEnabled != 0;
        return Task.FromResult(isOn
            ? new DiagnosticFinding(rule, DetectionState.Optimal, currentValue: "Game Mode ativo")
            : new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: "desativado", desiredValue: "ativo"));
    }
}
