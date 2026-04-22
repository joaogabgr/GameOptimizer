using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

[SupportedOSPlatform("windows")]
public sealed class XboxGameBarDetector : IRuleDetector
{
    public string RuleId => "xbox_gamebar_off";

    private readonly IRegistryReader _reader;

    public XboxGameBarDetector(IRegistryReader reader) => _reader = reader;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var useNexus = _reader.ReadDword(RegistryHive.CurrentUser,
            XboxGameBarOffApplier.GameBarKey, XboxGameBarOffApplier.UseNexusKey);
        var appCapture = _reader.ReadDword(RegistryHive.CurrentUser,
            XboxGameBarOffApplier.GameDvrKey, XboxGameBarOffApplier.AppCaptureEnabled);
        var gameDvr = _reader.ReadDword(RegistryHive.CurrentUser,
            XboxGameBarOffApplier.SystemGameConfigKey, XboxGameBarOffApplier.GameDvrEnabled);

        var allOff = (useNexus ?? 1) == 0 && (appCapture ?? 1) == 0 && (gameDvr ?? 1) == 0;
        return Task.FromResult(allOff
            ? new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: "Game Bar + captura off")
            : new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: $"UseNexus={useNexus}, AppCapture={appCapture}, GameDVR={gameDvr}",
                desiredValue: "todos = 0"));
    }
}
