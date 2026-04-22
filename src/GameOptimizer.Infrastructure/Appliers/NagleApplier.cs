using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Desabilita Nagle + delayed ACK em cada interface ativa:
/// HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{GUID}
///   TcpAckFrequency=1, TCPNoDelay=1, TcpDelAckTicks=0
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class NagleApplier : IRuleApplier
{
    public string RuleId => "disable_nagle";

    private const string BasePath = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
    private static readonly string[] ValueNames = ["TcpAckFrequency", "TCPNoDelay", "TcpDelAckTicks"];
    private static readonly int[] DesiredValues = [1, 1, 0];

    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    public NagleApplier(IRegistryReader reader, IRegistryWriter writer)
    {
        _reader = reader;
        _writer = writer;
    }

    private static IEnumerable<string> ActiveInterfaceGuids() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(ni => ni.OperationalStatus == OperationalStatus.Up &&
                         ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Select(ni => ni.Id);

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var entries = new List<RegistrySnapshotEntry>();
        foreach (var guid in ActiveInterfaceGuids())
        {
            var key = $@"{BasePath}\{guid}";
            foreach (var name in ValueNames)
            {
                var current = _reader.ReadDword(RegistryHive.LocalMachine, key, name);
                entries.Add(new RegistrySnapshotEntry(
                    RegistryHive.LocalMachine.ToString(), key, name, "DWord",
                    current, null, current.HasValue));
            }
        }
        return Task.FromResult(JsonSerializer.Serialize(new RegistrySnapshot(entries)));
    }

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        foreach (var guid in ActiveInterfaceGuids())
        {
            var key = $@"{BasePath}\{guid}";
            for (var i = 0; i < ValueNames.Length; i++)
            {
                _writer.WriteDword(RegistryHive.LocalMachine, key, ValueNames[i], DesiredValues[i]);
            }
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
