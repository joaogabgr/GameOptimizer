using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Application.Drivers;

/// <summary>
/// Casa <see cref="InstalledDriver"/> com <see cref="AvailableDriverUpdate"/> pelo
/// Hardware ID normalizado e, quando houver múltiplos candidatos, escolhe o de maior
/// versão. Classe pura — sem I/O — para facilitar testes.
/// </summary>
public static class DriverUpdateCorrelator
{
    public sealed record CorrelatedDriver(
        InstalledDriver Installed,
        AvailableDriverUpdate? Update,
        DriverUpdateState State);

    public static IReadOnlyList<CorrelatedDriver> Correlate(
        IReadOnlyList<InstalledDriver> installed,
        IReadOnlyList<AvailableDriverUpdate> updates)
    {
        var byId = updates
            .Where(u => !string.IsNullOrWhiteSpace(u.HardwareId))
            .GroupBy(u => NormalizeHardwareId(u.HardwareId), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(u => ParseVersion(u.NewVersion)).First(),
                          StringComparer.OrdinalIgnoreCase);

        var list = new List<CorrelatedDriver>(installed.Count);
        foreach (var drv in installed)
        {
            var key = NormalizeHardwareId(drv.HardwareId);
            AvailableDriverUpdate? match = null;
            if (!string.IsNullOrEmpty(key) && byId.TryGetValue(key, out var candidate))
            {
                match = candidate;
            }

            DriverUpdateState state;
            if (match is null)
            {
                state = DriverUpdateState.Unknown;
            }
            else if (ParseVersion(match.NewVersion) > ParseVersion(drv.Version))
            {
                state = DriverUpdateState.Outdated;
            }
            else
            {
                state = DriverUpdateState.UpToDate;
                match = null; // já na versão atual → não expõe "update"
            }

            list.Add(new CorrelatedDriver(drv, match, state));
        }
        return list;
    }

    /// <summary>
    /// Normaliza Hardware ID removendo revisão e sufixos comuns. Ex:
    /// "PCI\VEN_10DE&amp;DEV_1F82&amp;SUBSYS_...&amp;REV_A1" → "PCI\VEN_10DE&amp;DEV_1F82".
    /// Isso aumenta match cross-source (WU usa IDs mais curtos).
    /// </summary>
    public static string NormalizeHardwareId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return string.Empty;
        }
        var s = id.ToUpperInvariant();
        var amp = s.IndexOf("&SUBSYS_", StringComparison.Ordinal);
        if (amp > 0)
        {
            s = s[..amp];
        }
        amp = s.IndexOf("&REV_", StringComparison.Ordinal);
        if (amp > 0)
        {
            s = s[..amp];
        }
        return s;
    }

    /// <summary>Parse tolerante — driver versions são normalmente "x.y.z.w".</summary>
    public static Version ParseVersion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new Version(0, 0);
        }
        var cleaned = new string(raw.Where(c => char.IsDigit(c) || c == '.').ToArray())
            .Trim('.');
        if (string.IsNullOrEmpty(cleaned))
        {
            return new Version(0, 0);
        }
        return Version.TryParse(cleaned, out var v) ? v : new Version(0, 0);
    }
}
