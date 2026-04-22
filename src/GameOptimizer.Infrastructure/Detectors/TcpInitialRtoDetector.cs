using System.Globalization;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Inspeciona o RTO inicial do TCP (Retransmission Timeout). Default Windows = 1000ms.
/// Alvo: 300ms — retransmite 3x mais rápido em redes com packet loss (WiFi, mobile).
/// </summary>
public sealed class TcpInitialRtoDetector : IRuleDetector
{
    public string RuleId => "tcp_fast_rto";

    private const string Header = "Initial RTO";
    private const int Target = 300;

    private readonly INetshTcpGlobalProbe _probe;

    public TcpInitialRtoDetector(INetshTcpGlobalProbe probe) => _probe = probe;

    public async Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var value = await _probe.GetValueAsync(Header, ct).ConfigureAwait(false);
        if (value is null)
        {
            return new DiagnosticFinding(rule, DetectionState.Unknown,
                reason: "netsh falhou ou saída inesperada");
        }
        var ms = TryParseMilliseconds(value);
        if (ms is null)
        {
            return new DiagnosticFinding(rule, DetectionState.Unknown,
                currentValue: value, reason: "valor não numérico");
        }

        return ms <= Target
            ? new DiagnosticFinding(rule, DetectionState.Optimal, currentValue: $"{ms}ms")
            : new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: $"{ms}ms", desiredValue: $"{Target}ms");
    }

    internal static int? TryParseMilliseconds(string raw)
    {
        // netsh imprime ou "1000" ou "1000 ms" dependendo da build
        var digits = new string(raw.Trim().TakeWhile(c => char.IsDigit(c)).ToArray());
        return int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
    }
}
