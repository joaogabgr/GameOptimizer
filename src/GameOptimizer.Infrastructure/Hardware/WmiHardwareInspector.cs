using System.Management;
using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Hardware;

/// <summary>
/// Coleta perfil de hardware via WMI (Win32_Processor, Win32_VideoController, etc.).
/// Chamadas WMI são relativamente caras (100–500ms cada) — por isso o resultado
/// é geralmente cacheado em nível de aplicação (uma coleta por sessão).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WmiHardwareInspector : IHardwareInspector
{
    public Task<HardwareProfile> GetProfileAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var cpu = QueryCpu();
        var gpu = QueryGpu();
        var memory = QueryMemory();
        var storage = QueryPrimaryStorage();
        var mb = QueryMotherboard();
        var win = QueryWindows();

        return Task.FromResult(new HardwareProfile(cpu, gpu, memory, storage, mb, win));
    }

    private static CpuInfo QueryCpu()
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor");
        foreach (var obj in searcher.Get())
        {
            return new CpuInfo(
                Name: (string?)obj["Name"] ?? "Unknown",
                Manufacturer: (string?)obj["Manufacturer"] ?? "Unknown",
                PhysicalCores: Convert.ToInt32(obj["NumberOfCores"] ?? 0),
                LogicalCores: Convert.ToInt32(obj["NumberOfLogicalProcessors"] ?? 0),
                MaxClockMhz: Convert.ToUInt32(obj["MaxClockSpeed"] ?? 0u));
        }
        return new CpuInfo("Unknown", "Unknown", 0, 0, 0);
    }

    private static GpuInfo QueryGpu()
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT Name, AdapterRAM, DriverVersion FROM Win32_VideoController");
        GpuInfo? best = null;
        foreach (var obj in searcher.Get())
        {
            var name = (string?)obj["Name"] ?? "Unknown";
            var vendor = DetectVendor(name);
            // AdapterRAM em Win32_VideoController é truncado em 4GB em GPUs modernas.
            var vram = Convert.ToUInt64(obj["AdapterRAM"] ?? 0ul);
            var driver = obj["DriverVersion"] as string;
            var info = new GpuInfo(name, vendor, vram, driver);
            if (best is null || (vendor != GpuVendor.Unknown && best.Vendor == GpuVendor.Unknown))
            {
                best = info;
            }
        }
        return best ?? new GpuInfo("Unknown", GpuVendor.Unknown, 0, null);
    }

    private static GpuVendor DetectVendor(string gpuName)
    {
        if (string.IsNullOrEmpty(gpuName))
        {
            return GpuVendor.Unknown;
        }
        if (gpuName.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
            gpuName.Contains("GeForce", StringComparison.OrdinalIgnoreCase) ||
            gpuName.Contains("RTX", StringComparison.OrdinalIgnoreCase) ||
            gpuName.Contains("GTX", StringComparison.OrdinalIgnoreCase))
        {
            return GpuVendor.Nvidia;
        }
        if (gpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase) ||
            gpuName.Contains("Radeon", StringComparison.OrdinalIgnoreCase) ||
            gpuName.Contains("RX ", StringComparison.OrdinalIgnoreCase))
        {
            return GpuVendor.Amd;
        }
        if (gpuName.Contains("Intel", StringComparison.OrdinalIgnoreCase) ||
            gpuName.Contains("Arc ", StringComparison.OrdinalIgnoreCase))
        {
            return GpuVendor.Intel;
        }
        return GpuVendor.Unknown;
    }

    private static MemoryInfo QueryMemory()
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT Capacity, Speed, ConfiguredClockSpeed FROM Win32_PhysicalMemory");

        ulong totalBytes = 0;
        uint maxConfigured = 0;
        uint maxSupported = 0;
        var count = 0;

        foreach (var obj in searcher.Get())
        {
            count++;
            totalBytes += Convert.ToUInt64(obj["Capacity"] ?? 0ul);
            var configured = Convert.ToUInt32(obj["ConfiguredClockSpeed"] ?? 0u);
            var supported = Convert.ToUInt32(obj["Speed"] ?? 0u);
            if (configured > maxConfigured)
            {
                maxConfigured = configured;
            }
            if (supported > maxSupported)
            {
                maxSupported = supported;
            }
        }

        return new MemoryInfo(totalBytes, maxConfigured, maxSupported, count);
    }

    private static StorageInfo QueryPrimaryStorage()
    {
        using var disks = new ManagementObjectSearcher(
            new ManagementScope(@"\\.\root\microsoft\windows\storage"),
            new ObjectQuery("SELECT Model, MediaType, Size FROM MSFT_PhysicalDisk"));

        try
        {
            foreach (var obj in disks.Get())
            {
                var model = (string?)obj["Model"] ?? "Unknown";
                // MediaType: 3 = HDD, 4 = SSD, 5 = SCM
                var mediaType = Convert.ToInt32(obj["MediaType"] ?? 0);
                var size = Convert.ToUInt64(obj["Size"] ?? 0ul);
                return new StorageInfo(model, mediaType == 4 || mediaType == 5, size, 0);
            }
        }
#pragma warning disable CA1031
        catch
#pragma warning restore CA1031
        {
            // Fallback para Win32_DiskDrive abaixo.
        }

        using var fallback = new ManagementObjectSearcher(
            "SELECT Model, Size FROM Win32_DiskDrive WHERE Index = 0");
        foreach (var obj in fallback.Get())
        {
            return new StorageInfo(
                (string?)obj["Model"] ?? "Unknown",
                IsSolidState: false,
                Convert.ToUInt64(obj["Size"] ?? 0ul),
                0);
        }

        return new StorageInfo("Unknown", false, 0, 0);
    }

    private static MotherboardInfo QueryMotherboard()
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT Manufacturer, Product FROM Win32_BaseBoard");
        foreach (var obj in searcher.Get())
        {
            var mfr = (string?)obj["Manufacturer"] ?? "Unknown";
            var prod = (string?)obj["Product"] ?? "Unknown";

            string? bios = null;
            using var biosSearcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS");
            foreach (var b in biosSearcher.Get())
            {
                bios = b["SMBIOSBIOSVersion"] as string;
                break;
            }
            return new MotherboardInfo(mfr, prod, bios);
        }
        return new MotherboardInfo("Unknown", "Unknown", null);
    }

    private static WindowsInfo QueryWindows()
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT Caption, BuildNumber, Version FROM Win32_OperatingSystem");
        foreach (var obj in searcher.Get())
        {
            var caption = (string?)obj["Caption"] ?? "Unknown";
            var buildRaw = (string?)obj["BuildNumber"] ?? "0";
            _ = int.TryParse(buildRaw, out var build);
            var version = (string?)obj["Version"] ?? "0.0.0";
            return new WindowsInfo(caption, build, version);
        }
        return new WindowsInfo("Unknown", 0, "0.0.0");
    }
}
