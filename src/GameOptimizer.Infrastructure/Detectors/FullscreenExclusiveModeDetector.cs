using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

[SupportedOSPlatform("windows")]
public sealed class FullscreenExclusiveModeDetector : IRuleDetector
{
    public string RuleId => "fullscreen_exclusive_mode";

    private readonly IEnumerable<IGameProfile> _profiles;
    private readonly IRegistryReader _reader;

    public FullscreenExclusiveModeDetector(IEnumerable<IGameProfile> profiles, IRegistryReader reader)
    {
        _profiles = profiles;
        _reader = reader;
    }

    public async Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var detected = new List<string>();
        var configured = new List<string>();
        foreach (var profile in _profiles)
        {
            ct.ThrowIfCancellationRequested();
            DetectedGame? game;
            try
            {
                game = await profile.DetectAsync(ct).ConfigureAwait(false);
            }
#pragma warning disable CA1031
            catch
#pragma warning restore CA1031
            {
                continue;
            }
            if (game is null)
            {
                continue;
            }
            foreach (var exe in game.ExecutablePaths)
            {
                detected.Add(Path.GetFileName(exe));
                var value = _reader.ReadString(RegistryHive.CurrentUser,
                    FullscreenExclusiveModeApplier.KeyPath, exe);
                if (value?.Contains("DISABLEDXMAXIMIZEDWINDOWEDMODE", StringComparison.OrdinalIgnoreCase) == true)
                {
                    configured.Add(Path.GetFileName(exe));
                }
            }
        }

        if (detected.Count == 0)
        {
            return new DiagnosticFinding(rule, DetectionState.NotApplicable,
                reason: "Nenhum jogo suportado detectado");
        }

        if (configured.Count == detected.Count)
        {
            return new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: $"{configured.Count} jogo(s) com FSO off");
        }

        return new DiagnosticFinding(rule, DetectionState.Recommended,
            currentValue: $"{configured.Count}/{detected.Count} configurado(s)",
            desiredValue: "FSO off em todos");
    }
}
