using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Detecta VBS (Virtualization-Based Security) e HVCI via registro:
///  - HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\EnableVirtualizationBasedSecurity
///  - HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity\Enabled
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class VbsDetector : IRuleDetector
{
    public string RuleId => "disable_vbs_hvci";

    private readonly IRegistryReader _registry;

    public VbsDetector(IRegistryReader registry) => _registry = registry;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var vbs = _registry.ReadDword(
            RegistryHive.LocalMachine,
            @"SYSTEM\CurrentControlSet\Control\DeviceGuard",
            "EnableVirtualizationBasedSecurity") ?? 0;

        var hvci = _registry.ReadDword(
            RegistryHive.LocalMachine,
            @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity",
            "Enabled") ?? 0;

        var vbsOn = vbs != 0 || hvci != 0;

        var finding = vbsOn
            ? new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: $"VBS={vbs}, HVCI={hvci}",
                desiredValue: "VBS/HVCI off",
                reason: "Custo de virtualização em hardware do usuário")
            : new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: "VBS/HVCI já desabilitado");

        return Task.FromResult(finding);
    }
}
