using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Lê <c>fsutil behavior query DisableDeleteNotify</c>. 0 = TRIM habilitado
/// (o estado Windows default pra SSDs). 1 = desabilitado (problema — alguma
/// ferramenta ou clonagem desligou). Roda em ~50ms.
/// </summary>
public sealed class SsdTrimDetector : IRuleDetector
{
    public string RuleId => "ssd_trim_enforce";

    private readonly IProcessRunner _runner;

    public SsdTrimDetector(IProcessRunner runner) => _runner = runner;

    public async Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        if (!hardware.PrimaryStorage.IsSolidState)
        {
            return new DiagnosticFinding(rule, DetectionState.NotApplicable,
                reason: "Drive principal não é SSD — TRIM não se aplica");
        }

        var result = await _runner.RunAsync(
            "fsutil", new[] { "behavior", "query", "DisableDeleteNotify" }, ct).ConfigureAwait(false);
        if (!result.Success)
        {
            return new DiagnosticFinding(rule, DetectionState.Unknown,
                reason: "fsutil exigiu admin ou falhou");
        }

        var ntfs = ParseBehavior(result.StdOut, "NTFS");
        var refs = ParseBehavior(result.StdOut, "ReFS");

        if (ntfs is null && refs is null)
        {
            return new DiagnosticFinding(rule, DetectionState.Unknown,
                reason: "saída inesperada do fsutil");
        }

        // 0 = TRIM habilitado (desejado); qualquer outra coisa = desabilitado
        var trimEnabled = (ntfs ?? 0) == 0 && (refs ?? 0) == 0;
        var summary = $"NTFS={ntfs?.ToString() ?? "?"}, ReFS={refs?.ToString() ?? "?"} (0=TRIM on)";

        return trimEnabled
            ? new DiagnosticFinding(rule, DetectionState.Optimal, currentValue: summary)
            : new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: summary,
                desiredValue: "DisableDeleteNotify = 0",
                reason: "TRIM está desabilitado — performance de escrita degrada com o tempo");
    }

    /// <summary>
    /// Formato da saída do fsutil (Win10/11):
    /// <code>
    /// NTFS DisableDeleteNotify = 0   (Disabled)
    /// ReFS DisableDeleteNotify = 0   (Disabled)
    /// </code>
    /// </summary>
    internal static int? ParseBehavior(string output, string fsName)
    {
        foreach (var raw in output.Split('\n'))
        {
            var line = raw.TrimEnd('\r').TrimStart();
            if (!line.StartsWith(fsName + " ", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var eq = line.IndexOf('=');
            if (eq < 0)
            {
                continue;
            }
            var rest = line[(eq + 1)..].TrimStart();
            var digits = new string(rest.TakeWhile(char.IsDigit).ToArray());
            if (int.TryParse(digits, out var v))
            {
                return v;
            }
        }
        return null;
    }
}
