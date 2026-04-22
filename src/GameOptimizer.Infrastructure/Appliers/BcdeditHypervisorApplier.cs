using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Infrastructure.Detectors;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Desliga o hypervisor launch type via <c>bcdedit /set hypervisorlaunchtype off</c>.
/// Captura valor anterior para revert. Requer reboot e admin.
/// </summary>
public sealed class BcdeditHypervisorApplier : IRuleApplier
{
    public string RuleId => "disable_hypervisor_launch";

    private readonly IProcessRunner _runner;

    public BcdeditHypervisorApplier(IProcessRunner runner) => _runner = runner;

    public async Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync("bcdedit", new[] { "/enum", "{current}" }, ct).ConfigureAwait(false);
        var previous = HypervisorLaunchDetector.ParseHypervisorLaunch(result.StdOut) ?? "Auto";
        return JsonSerializer.Serialize(new { previous });
    }

    public async Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync(
            "bcdedit",
            new[] { "/set", "hypervisorlaunchtype", "off" },
            ct).ConfigureAwait(false);

        if (!result.Success)
        {
            throw new InvalidOperationException($"bcdedit falhou ({result.ExitCode}): {result.StdErr}");
        }
    }

    public async Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(snapshotJson);
        var previous = doc.RootElement.GetProperty("previous").GetString() ?? "Auto";
        var normalized = previous.Equals("Off", StringComparison.OrdinalIgnoreCase) ? "off" : "auto";

        var result = await _runner.RunAsync(
            "bcdedit",
            new[] { "/set", "hypervisorlaunchtype", normalized },
            ct).ConfigureAwait(false);

        if (!result.Success)
        {
            throw new InvalidOperationException($"bcdedit revert falhou: {result.StdErr}");
        }
    }
}
