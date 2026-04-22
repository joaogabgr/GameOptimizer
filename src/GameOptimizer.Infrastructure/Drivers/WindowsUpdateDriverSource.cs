using System.Globalization;
using System.Runtime.Versioning;
using GameOptimizer.Application.Drivers;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Infrastructure.Drivers;

/// <summary>
/// Consulta a Microsoft Update COM API (<c>Microsoft.Update.Session</c>) por updates
/// de driver aplicáveis a esta máquina. Usa late-binding (<see langword="dynamic"/>)
/// para evitar uma referência dura a WUApiLib — isso mantém o assembly portátil e
/// permite que a busca falhe graciosamente quando o serviço estiver offline.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsUpdateDriverSource : IDriverUpdateSource
{
    public string Name => "WindowsUpdate";

    public Task<IReadOnlyList<AvailableDriverUpdate>> CheckAsync(
        IReadOnlyList<InstalledDriver> installed,
        CancellationToken ct = default)
        => Task.Run<IReadOnlyList<AvailableDriverUpdate>>(() => Search(installed, ct), ct);

    private static IReadOnlyList<AvailableDriverUpdate> Search(
        IReadOnlyList<InstalledDriver> installed,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session")
            ?? throw new InvalidOperationException("Microsoft.Update.Session indisponível.");
        dynamic session = Activator.CreateInstance(sessionType)!;
        dynamic searcher = session.CreateUpdateSearcher();

        // IsInstalled=0: só o que ainda não está na máquina; Type='Driver': apenas drivers.
        dynamic searchResult = searcher.Search("IsInstalled=0 and Type='Driver'");
        dynamic updates = searchResult.Updates;

        var installedByHwId = installed
            .Where(d => !string.IsNullOrWhiteSpace(d.HardwareId))
            .GroupBy(d => DriverUpdateCorrelator.NormalizeHardwareId(d.HardwareId),
                     StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var results = new List<AvailableDriverUpdate>();
        int count = updates.Count;
        for (int i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            dynamic upd = updates[i];

            string hwId = ReadHardwareId(upd);
            if (string.IsNullOrWhiteSpace(hwId))
            {
                continue;
            }

            string updateId = SafeString(() => (string)upd.Identity.UpdateID);
            string title = SafeString(() => (string)upd.Title);
            string? provider = SafeNullable(() => (string)upd.DriverProvider);
            string? version = SafeNullable(() => (string)upd.DriverVerVersion);
            DateTimeOffset? date = SafeNullableDate(() => (DateTime)upd.DriverVerDate);
            long size = SafeLong(() => (long)Convert.ToDecimal(upd.MaxDownloadSize, CultureInfo.InvariantCulture));
            bool whql = true; // WU só publica WHQL por default

            results.Add(new AvailableDriverUpdate(
                UpdateId: updateId,
                HardwareId: hwId,
                Title: title,
                NewVersion: version,
                NewDate: date,
                Provider: provider,
                Source: DriverUpdateSource.WindowsUpdate,
                SizeBytes: size,
                IsWhql: whql));

            // Marca que existe uma instalação correspondente para debugar/log futuro.
            _ = installedByHwId;
        }

        return results;
    }

    private static string ReadHardwareId(dynamic upd)
    {
        try
        {
            var raw = (string)upd.DriverHardwareID;
            return raw ?? string.Empty;
        }
#pragma warning disable CA1031
        catch
#pragma warning restore CA1031
        {
            return string.Empty;
        }
    }

    private static string SafeString(Func<string> fn)
    {
        try { return fn() ?? string.Empty; }
#pragma warning disable CA1031
        catch { return string.Empty; }
#pragma warning restore CA1031
    }

    private static string? SafeNullable(Func<string> fn)
    {
        try { var v = fn(); return string.IsNullOrWhiteSpace(v) ? null : v; }
#pragma warning disable CA1031
        catch { return null; }
#pragma warning restore CA1031
    }

    private static DateTimeOffset? SafeNullableDate(Func<DateTime> fn)
    {
        try { return new DateTimeOffset(DateTime.SpecifyKind(fn(), DateTimeKind.Utc)); }
#pragma warning disable CA1031
        catch { return null; }
#pragma warning restore CA1031
    }

    private static long SafeLong(Func<long> fn)
    {
        try { return fn(); }
#pragma warning disable CA1031
        catch { return 0; }
#pragma warning restore CA1031
    }
}
