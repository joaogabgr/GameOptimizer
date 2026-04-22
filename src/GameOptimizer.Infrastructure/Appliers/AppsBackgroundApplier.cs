using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Bloqueia apps UWP de rodar em segundo plano. Setta a policy em HKLM
/// (afeta todos os usuários — requer admin) e o flag per-user HKCU que controla
/// o switch visível em Settings → Privacidade → Background apps.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class AppsBackgroundApplier : IRuleApplier
{
    public string RuleId => "apps_background_off";

    internal const string PolicyKey = @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy";
    internal const string PolicyValue = "LetAppsRunInBackground";
    internal const string UserKey = @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications";
    internal const string UserValue = "GlobalUserDisabled";

    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    public AppsBackgroundApplier(IRegistryReader reader, IRegistryWriter writer)
    {
        _reader = reader;
        _writer = writer;
    }

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var snap = new RegistrySnapshot(
        [
            RegistrySnapshotHelper.CaptureDword(_reader, RegistryHive.LocalMachine, PolicyKey, PolicyValue),
            RegistrySnapshotHelper.CaptureDword(_reader, RegistryHive.CurrentUser, UserKey, UserValue),
        ]);
        return Task.FromResult(JsonSerializer.Serialize(snap));
    }

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        _writer.WriteDword(RegistryHive.LocalMachine, PolicyKey, PolicyValue, 2); // Force Deny (GPO)
        _writer.WriteDword(RegistryHive.CurrentUser, UserKey, UserValue, 1);
        return Task.CompletedTask;
    }

    public Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        var snap = JsonSerializer.Deserialize<RegistrySnapshot>(snapshotJson)
                   ?? throw new InvalidOperationException("Snapshot inválido.");
        foreach (var entry in snap.Entries)
        {
            RegistrySnapshotHelper.Restore(_writer, entry);
        }
        return Task.CompletedTask;
    }
}
