using System.Diagnostics;
using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.AntiCheat;

/// <summary>
/// Detecta anticheats cruzando assinaturas (JSON embedded) com:
///  - processos em execução (via Process.GetProcesses())
///  - drivers kernel running (via <see cref="ISystemDriverEnumerator"/>)
///
/// Implementa ambas as interfaces <see cref="IAntiCheatDetector"/> (compatível com Sprints 1–4)
/// e <see cref="IAntiCheatDetailedDetector"/> (novo, com evidências). Sprint 5.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ComprehensiveAntiCheatDetector : IAntiCheatDetector, IAntiCheatDetailedDetector
{
    private readonly IAntiCheatSignatureProvider _signatures;
    private readonly ISystemDriverEnumerator _drivers;

    public ComprehensiveAntiCheatDetector(
        IAntiCheatSignatureProvider signatures,
        ISystemDriverEnumerator drivers)
    {
        _signatures = signatures;
        _drivers = drivers;
    }

    public async Task<IReadOnlyCollection<AntiCheatType>> DetectRunningAsync(CancellationToken ct = default)
    {
        var detailed = await DetectDetailedAsync(ct).ConfigureAwait(false);
        return detailed.Select(d => d.Type).ToHashSet();
    }

    public async Task<IReadOnlyList<AntiCheatDetection>> DetectDetailedAsync(CancellationToken ct = default)
    {
        var processNames = EnumerateProcessNames();
        var driverNames = await _drivers.GetRunningDriverNamesAsync(ct).ConfigureAwait(false);

        var detections = new List<AntiCheatDetection>();
        foreach (var sig in _signatures.GetAll())
        {
            var matchedProcs = sig.Processes
                .Where(p => processNames.Contains(p))
                .ToList();
            var matchedDrivers = sig.Drivers
                .Where(d => driverNames.Contains(d))
                .ToList();

            if (matchedProcs.Count == 0 && matchedDrivers.Count == 0)
            {
                continue;
            }

            detections.Add(new AntiCheatDetection(
                sig.Type, sig.DisplayName, sig.KernelLevel,
                matchedProcs, matchedDrivers, sig.Notes));
        }
        return detections;
    }

    private static IReadOnlySet<string> EnumerateProcessNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                names.Add(p.ProcessName);
            }
#pragma warning disable CA1031
            catch
#pragma warning restore CA1031
            {
                // Alguns processos protegidos lançam Win32Exception.
            }
            finally
            {
                p.Dispose();
            }
        }
        return names;
    }
}
