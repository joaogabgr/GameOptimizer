using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Detecta estado do Game DVR (HKCU\System\GameConfigStore\GameDVR_Enabled)
/// e da política global (HKLM\SOFTWARE\Policies\Microsoft\Windows\GameDVR\AllowGameDVR).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class GameDvrDetector : IRuleDetector
{
    public string RuleId => "disable_game_dvr";

    private readonly IRegistryReader _registry;

    public GameDvrDetector(IRegistryReader registry) => _registry = registry;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var userEnabled = _registry.ReadDword(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled");
        var policyAllow = _registry.ReadDword(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR");

        var dvrOn = (userEnabled ?? 1) != 0 && (policyAllow ?? 1) != 0;

        var finding = dvrOn
            ? new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: "DVR ativo",
                desiredValue: "DVR desativado")
            : new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: "DVR já desativado");

        return Task.FromResult(finding);
    }
}
