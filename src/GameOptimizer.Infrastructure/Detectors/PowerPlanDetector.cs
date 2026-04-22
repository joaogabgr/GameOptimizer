using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Avalia o plano de energia ativo. Critério de "Optimal" é **semântico**: se o
/// nome do plano ativo indica ausência de throttling ("Ultimate", "High
/// Performance", "Desempenho Máximo" da Lenovo, "Maximum Performance", etc.),
/// consideramos já otimizado — não exigimos o GUID Microsoft específico.
///
/// <para>Isso importa em OEMs que substituem os planos padrão (Lenovo, Dell,
/// HP) por esquemas customizados equivalentes. Forçar o GUID Microsoft dava
/// falso positivo "Recommended" nessas máquinas.</para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PowerPlanDetector : IRuleDetector
{
    public string RuleId => "ultimate_power_plan";

    private const string UltimateGuid = "e9a42b02-d5df-448d-aa00-03f14749eb61";

    // Nomes (PT + EN + vendor-specific) que aceitamos como "plano de máxima performance"
    private static readonly string[] OptimalNameTokens =
    [
        "ultimate",
        "maximum performance",
        "high performance",
        "desempenho máximo",
        "desempenho maximo",
        "alto desempenho",
        "maximale leistung",
        "performances élevées",
        "alto rendimiento",
    ];

    private readonly IProcessRunner _runner;

    public PowerPlanDetector(IProcessRunner runner) => _runner = runner;

    public async Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync("powercfg", new[] { "/getactivescheme" }, ct).ConfigureAwait(false);
        if (!result.Success)
        {
            return new DiagnosticFinding(rule, DetectionState.Unknown,
                reason: $"powercfg exit={result.ExitCode}: {result.StdErr.Trim()}");
        }

        var (guid, name) = ParseActiveScheme(result.StdOut);
        if (string.IsNullOrEmpty(guid))
        {
            return new DiagnosticFinding(rule, DetectionState.Unknown,
                reason: "saída inesperada do powercfg");
        }

        var humanName = string.IsNullOrEmpty(name) ? $"plano {guid[..8]}..." : name;

        // GUID Ultimate Microsoft = obviamente Optimal
        if (guid.Equals(UltimateGuid, StringComparison.OrdinalIgnoreCase))
        {
            return new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: $"Ultimate Performance ({humanName})");
        }

        // Match por nome (OEMs como Lenovo/Dell substituem o plano padrão)
        if (IsOptimalByName(name))
        {
            return new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: humanName);
        }

        return new DiagnosticFinding(rule, DetectionState.Recommended,
            currentValue: humanName,
            desiredValue: "Ultimate Performance (ou plano equivalente sem throttling)");
    }

    /// <summary>Parseia saída PT/EN do powercfg /getactivescheme.</summary>
    internal static (string Guid, string Name) ParseActiveScheme(string output)
    {
        // Formato: "GUID do Esquema de Energia: 59d27ba8-... (Desempenho Máximo)"
        //       / "Power Scheme GUID: 381b4222-... (Balanced)"
        foreach (var line in output.Split('\n'))
        {
            var trimmed = line.Trim();
            foreach (var token in trimmed.Split(' ', '\t'))
            {
                if (Guid.TryParse(token, out var g))
                {
                    var name = ExtractParenthesized(trimmed);
                    return (g.ToString(), name);
                }
            }
        }
        return (string.Empty, string.Empty);
    }

    private static string ExtractParenthesized(string line)
    {
        var open = line.LastIndexOf('(');
        var close = line.LastIndexOf(')');
        if (open < 0 || close <= open)
        {
            return string.Empty;
        }
        return line[(open + 1)..close].Trim();
    }

    internal static bool IsOptimalByName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }
        var lower = name.ToLowerInvariant();
        return OptimalNameTokens.Any(token => lower.Contains(token, StringComparison.Ordinal));
    }
}
