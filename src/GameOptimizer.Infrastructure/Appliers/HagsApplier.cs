using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Define HwSchMode condicionalmente: 2 (on) em RTX 30/40 + CPU &gt;= 6 cores,
/// 1 (off) em GTX 10/16 ou &lt; 4 cores físicos, mantém estado atual caso contrário.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class HagsApplier : IRuleApplier
{
    public string RuleId => "conditional_hags";

    private const string KeyPath = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
    private const string ValueName = "HwSchMode";

    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;
    private readonly IHardwareInspector _hardware;

    public HagsApplier(IRegistryReader reader, IRegistryWriter writer, IHardwareInspector hardware)
    {
        _reader = reader;
        _writer = writer;
        _hardware = hardware;
    }

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var current = _reader.ReadDword(RegistryHive.LocalMachine, KeyPath, ValueName);
        var snap = new RegistrySnapshot(
        [
            new RegistrySnapshotEntry(
                RegistryHive.LocalMachine.ToString(), KeyPath, ValueName, "DWord",
                current, null, current.HasValue),
        ]);
        return Task.FromResult(JsonSerializer.Serialize(snap));
    }

    public async Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var hw = await _hardware.GetProfileAsync(ct).ConfigureAwait(false);
        var target = DecideTargetValue(hw);
        _writer.WriteDword(RegistryHive.LocalMachine, KeyPath, ValueName, target);
    }

    private static int DecideTargetValue(HardwareProfile hw)
    {
        var gpu = hw.Gpu.Name ?? string.Empty;
        var isModernRtx = hw.Gpu.Vendor == GpuVendor.Nvidia &&
            (gpu.Contains("RTX 30", StringComparison.OrdinalIgnoreCase) ||
             gpu.Contains("RTX 40", StringComparison.OrdinalIgnoreCase) ||
             gpu.Contains("RTX 50", StringComparison.OrdinalIgnoreCase));
        var isOld = gpu.Contains("GTX 10", StringComparison.OrdinalIgnoreCase) ||
                    gpu.Contains("GTX 16", StringComparison.OrdinalIgnoreCase);

        if (isModernRtx && hw.Cpu.PhysicalCores >= 6)
        {
            return 2;
        }
        if (isOld || hw.Cpu.PhysicalCores < 4)
        {
            return 1;
        }
        return 2;
    }

    public Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        var snap = JsonSerializer.Deserialize<RegistrySnapshot>(snapshotJson)
                   ?? throw new InvalidOperationException("Snapshot inválido.");
        var entry = snap.Entries[0];
        var hive = Enum.Parse<RegistryHive>(entry.Hive);
        if (entry.Existed && entry.DwordValue.HasValue)
        {
            _writer.WriteDword(hive, entry.SubKey, entry.ValueName, entry.DwordValue.Value);
        }
        else
        {
            _writer.DeleteValue(hive, entry.SubKey, entry.ValueName);
        }
        return Task.CompletedTask;
    }
}
