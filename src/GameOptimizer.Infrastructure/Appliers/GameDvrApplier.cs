using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Desabilita Game DVR + Xbox Game Bar via registro:
/// HKCU\System\GameConfigStore\GameDVR_Enabled = 0
/// HKLM\SOFTWARE\Policies\Microsoft\Windows\GameDVR\AllowGameDVR = 0
/// HKCU\Software\Microsoft\GameBar\AutoGameModeEnabled — preserva
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class GameDvrApplier : IRuleApplier
{
    public string RuleId => "disable_game_dvr";

    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    private static readonly (RegistryHive Hive, string Key, string Name, int DesiredValue)[] Targets =
    [
        (RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 0),
        (RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0),
    ];

    public GameDvrApplier(IRegistryReader reader, IRegistryWriter writer)
    {
        _reader = reader;
        _writer = writer;
    }

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var entries = Targets.Select(t =>
        {
            var current = _reader.ReadDword(t.Hive, t.Key, t.Name);
            return new RegistrySnapshotEntry(
                t.Hive.ToString(), t.Key, t.Name, "DWord",
                current, null, current.HasValue);
        }).ToList();

        var snap = new RegistrySnapshot(entries);
        return Task.FromResult(JsonSerializer.Serialize(snap));
    }

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        foreach (var t in Targets)
        {
            _writer.WriteDword(t.Hive, t.Key, t.Name, t.DesiredValue);
        }
        return Task.CompletedTask;
    }

    public Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        var snap = JsonSerializer.Deserialize<RegistrySnapshot>(snapshotJson)
                   ?? throw new InvalidOperationException("Snapshot inválido.");
        foreach (var entry in snap.Entries)
        {
            var hive = Enum.Parse<RegistryHive>(entry.Hive);
            if (entry.Existed && entry.DwordValue.HasValue)
            {
                _writer.WriteDword(hive, entry.SubKey, entry.ValueName, entry.DwordValue.Value);
            }
            else
            {
                _writer.DeleteValue(hive, entry.SubKey, entry.ValueName);
            }
        }
        return Task.CompletedTask;
    }
}
