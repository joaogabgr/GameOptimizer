using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Inspeciona se Receive Segment Coalescing está habilitado. "disabled" é o
/// estado alvo — reduz jitter em jogos ao custo de throughput irrelevante
/// em cenário doméstico.
/// </summary>
public sealed class TcpRscDetector : IRuleDetector
{
    public string RuleId => "tcp_disable_rsc";

    private const string Header = "Receive Segment Coalescing State";

    private readonly INetshTcpGlobalProbe _probe;

    public TcpRscDetector(INetshTcpGlobalProbe probe) => _probe = probe;

    public async Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var value = await _probe.GetValueAsync(Header, ct).ConfigureAwait(false);
        if (value is null)
        {
            return new DiagnosticFinding(rule, DetectionState.Unknown,
                reason: "netsh falhou ou saída inesperada");
        }
        return value.Equals("disabled", StringComparison.OrdinalIgnoreCase)
            ? new DiagnosticFinding(rule, DetectionState.Optimal, currentValue: value)
            : new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: value, desiredValue: "disabled");
    }
}
