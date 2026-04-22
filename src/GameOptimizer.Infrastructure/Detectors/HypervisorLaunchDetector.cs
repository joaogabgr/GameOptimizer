using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Detecta o setting <c>hypervisorlaunchtype</c> no BCD via <c>bcdedit /enum {current}</c>.
/// Complementa VBS/HVCI: sem desabilitar o launch type, o hypervisor permanece carregado.
/// </summary>
public sealed class HypervisorLaunchDetector : IRuleDetector
{
    public string RuleId => "disable_hypervisor_launch";

    private readonly IProcessRunner _runner;

    public HypervisorLaunchDetector(IProcessRunner runner) => _runner = runner;

    public async Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync("bcdedit", new[] { "/enum", "{current}" }, ct).ConfigureAwait(false);
        if (!result.Success)
        {
            return new DiagnosticFinding(rule, DetectionState.Unknown,
                reason: "bcdedit exigiu admin ou falhou");
        }

        var mode = ParseHypervisorLaunch(result.StdOut);

        return string.Equals(mode, "Off", StringComparison.OrdinalIgnoreCase)
            ? new DiagnosticFinding(rule, DetectionState.Optimal, currentValue: "Off")
            : new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: mode ?? "Auto",
                desiredValue: "Off",
                reason: "hypervisor ainda carregado no boot");
    }

    internal static string? ParseHypervisorLaunch(string bcdOutput)
    {
        foreach (var line in bcdOutput.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("hypervisorlaunchtype", StringComparison.OrdinalIgnoreCase))
            {
                var parts = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                return parts.Length >= 2 ? parts[1] : null;
            }
        }
        return null;
    }
}
