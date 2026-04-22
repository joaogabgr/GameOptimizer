using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Infrastructure.Detectors;

public sealed class BcdeditDynamicTickDetector : IRuleDetector
{
    public string RuleId => "bcdedit_dynamic_tick_off";

    private readonly IProcessRunner _runner;

    public BcdeditDynamicTickDetector(IProcessRunner runner) => _runner = runner;

    public async Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync("bcdedit", new[] { "/enum", "{current}" }, ct).ConfigureAwait(false);
        if (!result.Success)
        {
            return new DiagnosticFinding(rule, DetectionState.Unknown,
                reason: $"bcdedit exit={result.ExitCode}: {result.StdErr.Trim()}");
        }

        var value = BcdeditDynamicTickApplier.ParseDynamicTick(result.StdOut);
        var disabled = string.Equals(value, "Yes", StringComparison.OrdinalIgnoreCase);

        return disabled
            ? new DiagnosticFinding(rule, DetectionState.Optimal, currentValue: "disabledynamictick=Yes")
            : new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: value ?? "não setado (default = tick dinâmico ativo)",
                desiredValue: "Yes");
    }
}
