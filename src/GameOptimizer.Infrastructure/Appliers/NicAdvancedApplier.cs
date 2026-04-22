using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Detectors;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Aplica tweaks em todas as NICs físicas detectadas:
///  - *InterruptModeration = 0
///  - PnPCapabilities = 0x100 (desabilita power mgmt)
///  - EnableGreenEthernet = 0
/// Snapshot guarda valor anterior por-chave para revert.
/// Nem todas as NICs suportam todas as keywords — valores ausentes ficam ausentes no revert.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class NicAdvancedApplier : IRuleApplier
{
    public string RuleId => "nic_advanced_tweaks";

    private static readonly (string Name, int Desired)[] Targets =
    [
        ("*InterruptModeration", 0),
        ("PnPCapabilities", 0x100),
        ("EnableGreenEthernet", 0),
    ];

    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    public NicAdvancedApplier(IRegistryReader reader, IRegistryWriter writer)
    {
        _reader = reader;
        _writer = writer;
    }

    private IEnumerable<string> PhysicalAdapterPaths()
    {
        var physicalGuids = NetworkInterface
            .GetAllNetworkInterfaces()
            .Where(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                         ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
                         ni.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet)
            .Select(ni => ni.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var sub in _reader.GetSubKeyNames(RegistryHive.LocalMachine, NicAdvancedDetector.ClassPath))
        {
            if (sub.Length != 4 || !sub.All(char.IsDigit))
            {
                continue;
            }
            var path = $@"{NicAdvancedDetector.ClassPath}\{sub}";
            var instanceId = _reader.ReadString(RegistryHive.LocalMachine, path, "NetCfgInstanceId");
            if (!string.IsNullOrEmpty(instanceId) && physicalGuids.Contains(instanceId))
            {
                yield return path;
            }
        }
    }

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var entries = new List<RegistrySnapshotEntry>();
        foreach (var path in PhysicalAdapterPaths())
        {
            foreach (var (name, _) in Targets)
            {
                var current = _reader.ReadDword(RegistryHive.LocalMachine, path, name);
                entries.Add(new RegistrySnapshotEntry(
                    RegistryHive.LocalMachine.ToString(), path, name, "DWord",
                    current, null, current.HasValue));
            }
        }
        return Task.FromResult(JsonSerializer.Serialize(new RegistrySnapshot(entries)));
    }

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        foreach (var path in PhysicalAdapterPaths())
        {
            foreach (var (name, desired) in Targets)
            {
                _writer.WriteDword(RegistryHive.LocalMachine, path, name, desired);
            }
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
