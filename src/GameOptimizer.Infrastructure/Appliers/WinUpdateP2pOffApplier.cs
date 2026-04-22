using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Windows Update Delivery Optimization DownloadMode = 0 (HTTP only, sem P2P).
/// Valores oficiais MS: 0=HTTP only, 1=HTTP+peers same NAT, 2=HTTP+peers internet,
/// 3=HTTP+peers internet+group, 99=Simple mode, 100=Bypass.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WinUpdateP2pOffApplier : IRuleApplier
{
    public string RuleId => "win_update_p2p_off";

    internal const string KeyPath = @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization";
    internal const string ValueName = "DODownloadMode";

    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    public WinUpdateP2pOffApplier(IRegistryReader reader, IRegistryWriter writer)
    {
        _reader = reader;
        _writer = writer;
    }

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var snap = new RegistrySnapshot(
        [
            RegistrySnapshotHelper.CaptureDword(_reader, RegistryHive.LocalMachine, KeyPath, ValueName),
        ]);
        return Task.FromResult(JsonSerializer.Serialize(snap));
    }

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        _writer.WriteDword(RegistryHive.LocalMachine, KeyPath, ValueName, 0);
        return Task.CompletedTask;
    }

    public Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        var snap = JsonSerializer.Deserialize<RegistrySnapshot>(snapshotJson)
                   ?? throw new InvalidOperationException("Snapshot inválido.");
        RegistrySnapshotHelper.Restore(_writer, snap.Entries[0]);
        return Task.CompletedTask;
    }
}
