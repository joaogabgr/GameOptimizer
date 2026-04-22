using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Domain.ValueObjects;

/// <summary>
/// Snapshot imutável das capacidades de hardware relevantes para otimização.
/// </summary>
public sealed record HardwareProfile(
    CpuInfo Cpu,
    GpuInfo Gpu,
    MemoryInfo Memory,
    StorageInfo PrimaryStorage,
    MotherboardInfo Motherboard,
    WindowsInfo Windows);

public sealed record CpuInfo(
    string Name,
    string Manufacturer,
    int PhysicalCores,
    int LogicalCores,
    uint MaxClockMhz);

public sealed record GpuInfo(
    string Name,
    GpuVendor Vendor,
    ulong VramBytes,
    string? DriverVersion);

public sealed record MemoryInfo(
    ulong TotalBytes,
    uint ConfiguredSpeedMhz,
    uint MaxSpeedMhz,
    int ModuleCount)
{
    /// <summary>
    /// True quando a RAM está rodando abaixo da velocidade máxima (XMP/EXPO provavelmente desabilitado).
    /// </summary>
    public bool LikelyXmpDisabled =>
        MaxSpeedMhz > 0 && ConfiguredSpeedMhz > 0 && ConfiguredSpeedMhz < MaxSpeedMhz;
}

public sealed record StorageInfo(
    string Model,
    bool IsSolidState,
    ulong SizeBytes,
    ulong FreeBytes)
{
    public double FreePercent => SizeBytes == 0 ? 0 : (double)FreeBytes / SizeBytes * 100.0;
}

public sealed record MotherboardInfo(
    string Manufacturer,
    string Product,
    string? BiosVersion);

public sealed record WindowsInfo(
    string Caption,
    int BuildNumber,
    string Version)
{
    public bool IsWindows11 => BuildNumber >= 22000;
    public bool IsWindows10 => BuildNumber < 22000 && BuildNumber >= 19041;
}
