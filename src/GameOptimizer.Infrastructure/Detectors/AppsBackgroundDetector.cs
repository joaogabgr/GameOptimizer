using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

[SupportedOSPlatform("windows")]
public sealed class AppsBackgroundDetector : IRuleDetector
{
    public string RuleId => "apps_background_off";

    private readonly IRegistryReader _reader;

    public AppsBackgroundDetector(IRegistryReader reader) => _reader = reader;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var policy = _reader.ReadDword(RegistryHive.LocalMachine,
            AppsBackgroundApplier.PolicyKey, AppsBackgroundApplier.PolicyValue);
        var userFlag = _reader.ReadDword(RegistryHive.CurrentUser,
            AppsBackgroundApplier.UserKey, AppsBackgroundApplier.UserValue);

        var blocked = policy == 2 || userFlag == 1;
        return Task.FromResult(blocked
            ? new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: policy == 2 ? "policy=ForceDeny" : "HKCU=disabled")
            : new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: "apps em background permitidos",
                desiredValue: "bloqueados"));
    }
}
