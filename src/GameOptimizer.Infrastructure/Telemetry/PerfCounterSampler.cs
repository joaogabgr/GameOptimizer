using System.Diagnostics;
using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Telemetry;

/// <summary>
/// Amostra os 4 contadores fundamentais (CPU%, RAM disponível, Disk idle%,
/// Processor Queue Length) via <see cref="PerformanceCounter"/>. Singleton —
/// os contadores mantêm estado interno para cálculo de deltas entre amostras.
/// A primeira chamada a <see cref="PerformanceCounter.NextValue"/> sempre
/// retorna 0, por isso disparamos um "warmup" no construtor.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PerfCounterSampler : IPerformanceSampler
{
    private readonly PerformanceCounter _cpu;
    private readonly PerformanceCounter _availableMb;
    private readonly PerformanceCounter _diskIdle;
    private readonly PerformanceCounter _queueLength;
    private readonly long _totalMemoryMb;
    private readonly int _logicalThreads;
    private bool _disposed;

    public PerfCounterSampler()
    {
        _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total");
        _availableMb = new PerformanceCounter("Memory", "Available MBytes");
        _diskIdle = new PerformanceCounter("PhysicalDisk", "% Idle Time", "_Total");
        _queueLength = new PerformanceCounter("System", "Processor Queue Length");

        _totalMemoryMb = GetTotalMemoryMb();
        _logicalThreads = Environment.ProcessorCount;

        // Warm-up: descarta a primeira leitura (sempre zero para contadores de taxa).
        _cpu.NextValue();
        _diskIdle.NextValue();
    }

    public async Task<PerformanceSnapshot> SampleAsync(CancellationToken ct = default)
    {
        // Espera 500ms para ter delta válido entre medições.
        await Task.Delay(500, ct).ConfigureAwait(false);

        var cpu = Math.Clamp(_cpu.NextValue(), 0, 100);
        var diskIdle = Math.Clamp(_diskIdle.NextValue(), 0, 100);
        var available = (long)_availableMb.NextValue();
        var queue = (long)_queueLength.NextValue();

        return new PerformanceSnapshot(
            At: DateTimeOffset.UtcNow,
            CpuPercent: cpu,
            AvailableMemoryMB: available,
            TotalMemoryMB: _totalMemoryMb,
            DiskIdlePercent: diskIdle,
            ProcessorQueueLength: queue,
            LogicalThreads: _logicalThreads);
    }

    private static long GetTotalMemoryMb()
    {
        try
        {
            using var searcher = new System.Management.ManagementObjectSearcher(
                "SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem");
            foreach (var obj in searcher.Get())
            {
                var kb = Convert.ToInt64(obj["TotalVisibleMemorySize"] ?? 0L);
                return kb / 1024;
            }
        }
#pragma warning disable CA1031
        catch
#pragma warning restore CA1031
        {
            // Ignora — fallback 0.
        }
        return 0;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _cpu.Dispose();
        _availableMb.Dispose();
        _diskIdle.Dispose();
        _queueLength.Dispose();
        _disposed = true;
    }
}
