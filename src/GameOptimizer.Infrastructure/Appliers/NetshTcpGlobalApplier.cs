using System.Text.Json;
using System.Text.RegularExpressions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Applier paramétrico sobre <c>netsh int tcp set global &lt;name&gt;=&lt;value&gt;</c>.
/// Usa <c>netsh int tcp show global</c> para capturar estado anterior antes de aplicar.
///
/// <para>Cada instância cobre 1 regra → 1 par (netshParam, desiredValue).</para>
/// </summary>
public sealed class NetshTcpGlobalApplier : IRuleApplier
{
    public string RuleId { get; }

    private readonly IProcessRunner _runner;
    private readonly string _netshParam;
    private readonly string _desiredValue;
    private readonly Regex _lineRegex;

    public NetshTcpGlobalApplier(string ruleId, string netshParam, string desiredValue, IProcessRunner runner)
    {
        RuleId = ruleId;
        _netshParam = netshParam;
        _desiredValue = desiredValue;
        _runner = runner;

        // netsh int tcp show global saída:
        //   Receive Segment Coalescing State     : disabled
        //   Add-On Congestion Control Provider   : default
        // Parse tolerante a acentos e espaços.
        _lineRegex = new Regex(@"^(?<key>[^:]+?)\s*:\s*(?<value>\S.*)$",
            RegexOptions.Compiled | RegexOptions.Multiline);
    }

    public async Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync("netsh", new[] { "int", "tcp", "show", "global" }, ct)
            .ConfigureAwait(false);
        var previous = ParseParamFromGlobalOutput(result.StdOut, _netshParam);
        return JsonSerializer.Serialize(new { param = _netshParam, previous });
    }

    public async Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var args = new[] { "int", "tcp", "set", "global", $"{_netshParam}={_desiredValue}" };
        var result = await _runner.RunAsync("netsh", args, ct).ConfigureAwait(false);
        if (!result.Success)
        {
            throw new InvalidOperationException($"netsh falhou: {result.StdErr}");
        }
    }

    public async Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(snapshotJson);
        var previous = doc.RootElement.GetProperty("previous").GetString();
        if (string.IsNullOrEmpty(previous))
        {
            return;
        }
        var args = new[] { "int", "tcp", "set", "global", $"{_netshParam}={previous}" };
        await _runner.RunAsync("netsh", args, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Mapeia o nome do parâmetro netsh (ex: <c>rsc</c>) para o label humano usado
    /// na saída de <c>show global</c> (ex: <c>Receive Segment Coalescing State</c>).
    /// </summary>
    private static string MapParamToLabel(string param) => param.ToLowerInvariant() switch
    {
        "rsc" => "Receive Segment Coalescing State",
        "timestamps" => "RFC 1323 Timestamps",
        "autotuninglevel" => "Receive Window Auto-Tuning Level",
        "initialrto" => "Initial RTO",
        "maxsynretransmissions" => "Max SYN Retransmissions",
        _ => param,
    };

    internal string ParseParamFromGlobalOutput(string output, string param)
    {
        var label = MapParamToLabel(param);
        foreach (Match match in _lineRegex.Matches(output))
        {
            var key = match.Groups["key"].Value.Trim();
            if (key.Contains(label, StringComparison.OrdinalIgnoreCase))
            {
                return match.Groups["value"].Value.Trim();
            }
        }
        return string.Empty;
    }
}
