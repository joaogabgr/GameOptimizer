using System.Globalization;
using System.Management;
using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Infrastructure.Drivers;

/// <summary>
/// Enumera drivers via WMI Win32_PnPSignedDriver. Essa classe lista todo
/// driver PnP carregado (assinado ou não) — ~100-200 entradas num notebook.
/// A chamada leva tipicamente 1-3s.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WmiDriverEnumerator : IDriverEnumerator
{
    public Task<IReadOnlyList<InstalledDriver>> EnumerateAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var list = new List<InstalledDriver>(256);

        using var searcher = new ManagementObjectSearcher(
            "SELECT DeviceID, DeviceName, HardWareID, DriverVersion, DriverDate, " +
            "DriverProviderName, InfName, IsSigned, ClassGuid " +
            "FROM Win32_PnPSignedDriver");

        foreach (var obj in searcher.Get())
        {
            ct.ThrowIfCancellationRequested();

            var deviceId = obj["DeviceID"] as string ?? string.Empty;
            var deviceName = obj["DeviceName"] as string;
            if (string.IsNullOrWhiteSpace(deviceName))
            {
                continue;
            }

            var classGuid = obj["ClassGuid"] as string;
            var category = DriverCategoryClassifier.Classify(classGuid);

            list.Add(new InstalledDriver(
                DeviceId: deviceId,
                DeviceName: deviceName!,
                Category: category,
                HardwareId: FirstHardwareId(obj["HardWareID"]),
                Version: obj["DriverVersion"] as string,
                DriverDate: ParseWmiDate(obj["DriverDate"] as string),
                Provider: obj["DriverProviderName"] as string,
                InfName: obj["InfName"] as string,
                IsSigned: Convert.ToBoolean(obj["IsSigned"] ?? false, CultureInfo.InvariantCulture),
                ClassGuid: classGuid));
        }

        return Task.FromResult<IReadOnlyList<InstalledDriver>>(list);
    }

    private static string? FirstHardwareId(object? value)
    {
        if (value is string[] arr && arr.Length > 0)
        {
            return arr[0];
        }
        return value as string;
    }

    /// <summary>WMI dmtf datetime: yyyyMMddHHmmss.ffffff+ZZZ.</summary>
    private static DateTimeOffset? ParseWmiDate(string? wmiDate)
    {
        if (string.IsNullOrWhiteSpace(wmiDate) || wmiDate.Length < 14)
        {
            return null;
        }
        try
        {
            return ManagementDateTimeConverter.ToDateTime(wmiDate);
        }
#pragma warning disable CA1031
        catch
#pragma warning restore CA1031
        {
            return null;
        }
    }
}
