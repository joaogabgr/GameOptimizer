using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Desabilita VBS + HVCI via registro. Requer reboot para efeito completo.
/// Não mexe em Hyper-V launch type (isso é bcdedit, Sprint 3).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class VbsApplier : IRuleApplier
{
    public string RuleId => "disable_vbs_hvci";

    private static readonly (RegistryHive Hive, string Key, string Name, int Desired)[] Targets =
    [
        (RegistryHive.LocalMachine,
         @"SYSTEM\CurrentControlSet\Control\DeviceGuard",
         "EnableVirtualizationBasedSecurity", 0),
        (RegistryHive.LocalMachine,
         @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity",
         "Enabled", 0),
    ];

    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    public VbsApplier(IRegistryReader reader, IRegistryWriter writer)
    {
        _reader = reader;
        _writer = writer;
    }

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var entries = Targets.Select(t =>
        {
            var v = _reader.ReadDword(t.Hive, t.Key, t.Name);
            return new RegistrySnapshotEntry(t.Hive.ToString(), t.Key, t.Name, "DWord", v, null, v.HasValue);
        }).ToList();
        return Task.FromResult(JsonSerializer.Serialize(new RegistrySnapshot(entries)));
    }

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        foreach (var t in Targets)
        {
            _writer.WriteDword(t.Hive, t.Key, t.Name, t.Desired);
        }
        return Task.CompletedTask;
    }

    public Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        var snap = JsonSerializer.Deserialize<RegistrySnapshot>(snapshotJson)
                   ?? throw new InvalidOperationException("Snapshot inválido.");
        foreach (var e in snap.Entries)
        {
            var hive = Enum.Parse<RegistryHive>(e.Hive);
            if (e.Existed && e.DwordValue.HasValue)
            {
                _writer.WriteDword(hive, e.SubKey, e.ValueName, e.DwordValue.Value);
            }
            else
            {
                _writer.DeleteValue(hive, e.SubKey, e.ValueName);
            }
        }
        return Task.CompletedTask;
    }
}
