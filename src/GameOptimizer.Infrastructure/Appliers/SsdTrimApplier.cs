using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Garante TRIM habilitado (<c>fsutil behavior set DisableDeleteNotify 0</c>)
/// e executa <c>Optimize-Volume -ReTrim</c> no volume de sistema.
/// </summary>
public sealed class SsdTrimApplier : IRuleApplier
{
    public string RuleId => "ssd_trim_enforce";

    private readonly IProcessRunner _runner;

    public SsdTrimApplier(IProcessRunner runner) => _runner = runner;

    public async Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var result = await _runner
            .RunAsync("fsutil", new[] { "behavior", "query", "DisableDeleteNotify" }, ct)
            .ConfigureAwait(false);
        var disableDeleteNotify = result.StdOut.Contains("DisableDeleteNotify = 1", StringComparison.OrdinalIgnoreCase)
            ? 1 : 0;
        return JsonSerializer.Serialize(new { previousDisableDeleteNotify = disableDeleteNotify });
    }

    public async Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        // 1. Garante DeleteNotify ativo (TRIM on)
        await _runner.RunAsync("fsutil", new[] { "behavior", "set", "DisableDeleteNotify", "0" }, ct)
            .ConfigureAwait(false);

        // 2. Executa ReTrim via PowerShell
        var systemDrive = Environment.GetEnvironmentVariable("SystemDrive")?.Replace(":", string.Empty) ?? "C";
        var args = new[]
        {
            "-NoProfile", "-NonInteractive", "-Command",
            $"Optimize-Volume -DriveLetter {systemDrive} -ReTrim -ErrorAction SilentlyContinue",
        };
        await _runner.RunAsync("powershell.exe", args, ct).ConfigureAwait(false);
    }

    public async Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(snapshotJson);
        var previous = doc.RootElement.GetProperty("previousDisableDeleteNotify").GetInt32();
        await _runner.RunAsync("fsutil",
            new[] { "behavior", "set", "DisableDeleteNotify", previous.ToString() }, ct)
            .ConfigureAwait(false);
    }
}
