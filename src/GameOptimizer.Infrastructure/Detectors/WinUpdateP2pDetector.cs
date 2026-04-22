using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

[SupportedOSPlatform("windows")]
public sealed class WinUpdateP2pDetector : IRuleDetector
{
    public string RuleId => "win_update_p2p_off";

    private readonly IRegistryReader _reader;

    public WinUpdateP2pDetector(IRegistryReader reader) => _reader = reader;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var mode = _reader.ReadDword(RegistryHive.LocalMachine,
            WinUpdateP2pOffApplier.KeyPath, WinUpdateP2pOffApplier.ValueName);

        // Default Windows = 1 (peers same NAT) se ausente.
        return Task.FromResult(mode == 0
            ? new DiagnosticFinding(rule, DetectionState.Optimal, currentValue: "P2P desligado (HTTP only)")
            : new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: ModeDescription(mode),
                desiredValue: "0 (HTTP only)"));
    }

    private static string ModeDescription(int? mode) => mode switch
    {
        null => "default (1 - LAN peers)",
        0 => "0 (HTTP only)",
        1 => "1 (LAN peers)",
        2 => "2 (internet peers)",
        3 => "3 (internet + group)",
        99 => "99 (simple)",
        100 => "100 (bypass)",
        _ => $"{mode}",
    };
}
