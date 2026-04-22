namespace GameOptimizer.Domain.ValueObjects;

/// <summary>
/// Snapshot pontual de contadores de performance do Windows
/// (Perfmon / PerformanceCounter API).
/// </summary>
public sealed record PerformanceSnapshot(
    DateTimeOffset At,
    double CpuPercent,
    long AvailableMemoryMB,
    long TotalMemoryMB,
    double DiskIdlePercent,
    long ProcessorQueueLength,
    int LogicalThreads)
{
    /// <summary>CPU total saturada (>85% sustentado).</summary>
    public bool CpuBottleneck => CpuPercent > 85;

    /// <summary>RAM disponível &lt;10% da total → paginação agressiva iminente.</summary>
    public bool MemoryBottleneck =>
        TotalMemoryMB > 0 && (double)AvailableMemoryMB / TotalMemoryMB < 0.10;

    /// <summary>Disco parado &lt;20% do tempo → fila de I/O estrangulada.</summary>
    public bool DiskBottleneck => DiskIdlePercent < 20;

    /// <summary>Fila do scheduler &gt; 2× threads → CPU subdimensionada pra carga.</summary>
    public bool SchedulerBottleneck => ProcessorQueueLength > LogicalThreads * 2L;

    /// <summary>Qualquer um dos 4 indicadores estourou.</summary>
    public bool HasAnyBottleneck =>
        CpuBottleneck || MemoryBottleneck || DiskBottleneck || SchedulerBottleneck;
}
