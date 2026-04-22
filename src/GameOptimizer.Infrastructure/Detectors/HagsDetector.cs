using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// HwSchMode: 1 = off, 2 = on.
/// Recomenda on para NVIDIA RTX 30/40 + CPU &gt;= 6 cores físicos.
/// Recomenda off em GTX 10/16 ou CPU &lt; 4 cores físicos.
/// Em outros casos mantém neutro (Optimal = estado atual é aceitável).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class HagsDetector : IRuleDetector
{
    public string RuleId => "conditional_hags";

    private readonly IRegistryReader _registry;

    public HagsDetector(IRegistryReader registry) => _registry = registry;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var hagsValue = _registry.ReadDword(
            RegistryHive.LocalMachine,
            @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers",
            "HwSchMode") ?? 1;

        var hagsOn = hagsValue == 2;

        var shouldBeOn = hardware.Gpu.Vendor == GpuVendor.Nvidia &&
                        IsNvidiaModern(hardware.Gpu.Name) &&
                        hardware.Cpu.PhysicalCores >= 6;

        var shouldBeOff = IsOldGpu(hardware.Gpu.Name) || hardware.Cpu.PhysicalCores < 4;

        DiagnosticFinding finding;
        if (shouldBeOn && !hagsOn)
        {
            finding = new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: "HAGS off",
                desiredValue: "HAGS on",
                reason: "GPU/CPU modernos beneficiam de HAGS");
        }
        else if (shouldBeOff && hagsOn)
        {
            finding = new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: "HAGS on",
                desiredValue: "HAGS off",
                reason: "GPU/CPU antigos podem sofrer com HAGS");
        }
        else
        {
            finding = new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: hagsOn ? "HAGS on" : "HAGS off");
        }

        return Task.FromResult(finding);
    }

    private static bool IsNvidiaModern(string gpuName)
    {
        if (string.IsNullOrEmpty(gpuName))
        {
            return false;
        }
        // RTX 20 ou superior indica Turing+; HAGS tende a ajudar em Ampere (30) e Ada (40).
        return gpuName.Contains("RTX 30", StringComparison.OrdinalIgnoreCase)
            || gpuName.Contains("RTX 40", StringComparison.OrdinalIgnoreCase)
            || gpuName.Contains("RTX 50", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsOldGpu(string gpuName)
    {
        if (string.IsNullOrEmpty(gpuName))
        {
            return false;
        }
        return gpuName.Contains("GTX 10", StringComparison.OrdinalIgnoreCase)
            || gpuName.Contains("GTX 16", StringComparison.OrdinalIgnoreCase)
            || gpuName.Contains("GTX 9", StringComparison.OrdinalIgnoreCase);
    }
}
