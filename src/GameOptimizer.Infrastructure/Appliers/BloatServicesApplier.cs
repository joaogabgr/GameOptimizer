using System.Diagnostics;
using System.Runtime.Versioning;
using System.ServiceProcess;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Desabilita SysMain, WSearch, DiagTrack, DoSvc:
/// - Para o serviço (se rodando)
/// - Define startup = Disabled via <c>sc config</c>
/// Snapshot guarda startup mode anterior para reverter.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class BloatServicesApplier : IRuleApplier
{
    public string RuleId => "disable_bloat_services";

    private static readonly string[] TargetServices =
        ["SysMain", "WSearch", "DiagTrack", "DoSvc"];

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var snapshot = new Dictionary<string, string>();
        foreach (var name in TargetServices)
        {
            snapshot[name] = GetStartupMode(name) ?? "missing";
        }
        return Task.FromResult(JsonSerializer.Serialize(snapshot));
    }

    public async Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        foreach (var name in TargetServices)
        {
            if (GetStartupMode(name) is null)
            {
                continue;
            }
            TryStop(name);
            await RunScAsync("config", name, "start=", "disabled").ConfigureAwait(false);
        }
    }

    public async Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        var snapshot = JsonSerializer.Deserialize<Dictionary<string, string>>(snapshotJson)
                       ?? throw new InvalidOperationException("Snapshot inválido.");
        foreach (var (name, mode) in snapshot)
        {
            if (string.Equals(mode, "missing", StringComparison.Ordinal))
            {
                continue;
            }
            var scMode = MapScMode(mode);
            await RunScAsync("config", name, "start=", scMode).ConfigureAwait(false);
        }
    }

    private static string? GetStartupMode(string serviceName)
    {
        try
        {
            using var svc = new ServiceController(serviceName);
            var type = svc.StartType;
            return type.ToString();
        }
#pragma warning disable CA1031
        catch
#pragma warning restore CA1031
        {
            return null;
        }
    }

    private static void TryStop(string serviceName)
    {
        try
        {
            using var svc = new ServiceController(serviceName);
            if (svc.Status == ServiceControllerStatus.Running || svc.Status == ServiceControllerStatus.StartPending)
            {
                svc.Stop();
                svc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
            }
        }
#pragma warning disable CA1031
        catch
#pragma warning restore CA1031
        {
            // Algum serviço pode não aceitar parada — segue pra config.
        }
    }

    private static string MapScMode(string startType) => startType switch
    {
        "Boot" => "boot",
        "System" => "system",
        "Automatic" => "auto",
        "Manual" => "demand",
        "Disabled" => "disabled",
        _ => "demand",
    };

    private static async Task RunScAsync(params string[] args)
    {
        var psi = new ProcessStartInfo("sc.exe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            UseShellExecute = false,
        };
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }
        using var p = Process.Start(psi);
        if (p is null)
        {
            return;
        }
        await p.WaitForExitAsync().ConfigureAwait(false);
    }
}
