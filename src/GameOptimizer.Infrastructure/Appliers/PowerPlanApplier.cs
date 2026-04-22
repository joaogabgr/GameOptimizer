using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Infrastructure.Detectors;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Tenta ativar Ultimate Performance. Se não estiver disponível (Home, Lenovo,
/// Dell OEM etc.), cai em High Performance ou em plano OEM equivalente já
/// presente. Valida pós-apply lendo <c>/getactivescheme</c> e falha com
/// mensagem clara se o sistema não aceitou a troca.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PowerPlanApplier : IRuleApplier
{
    public string RuleId => "ultimate_power_plan";

    private const string UltimateGuid = "e9a42b02-d5df-448d-aa00-03f14749eb61";
    private const string HighPerfGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    private const string ProcessorSubGuid = "54533251-82be-4824-96c1-47b60b740d00";
    private const string MinProcessorState = "893dee8e-2bef-41e0-89c6-b55d0929964c";
    private const string MaxProcessorState = "bc5038f7-23e0-4960-96da-33abaf5935ec";

    private readonly IProcessRunner _runner;

    public PowerPlanApplier(IProcessRunner runner) => _runner = runner;

    public async Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync("powercfg", new[] { "/getactivescheme" }, ct).ConfigureAwait(false);
        var (guid, name) = PowerPlanDetector.ParseActiveScheme(result.StdOut);
        return JsonSerializer.Serialize(new { activeGuid = guid, activeName = name });
    }

    public async Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var targetGuid = await ResolveTargetGuidAsync(ct).ConfigureAwait(false);
        if (targetGuid is null)
        {
            throw new InvalidOperationException(
                "Nenhum plano de alta performance disponível e duplicar Ultimate falhou. " +
                "Pode ser Windows Home com Ultimate ocultado — tente 'powercfg -duplicatescheme' manualmente.");
        }

        var setActive = await _runner.RunAsync("powercfg",
            new[] { "/setactive", targetGuid }, ct).ConfigureAwait(false);
        if (!setActive.Success)
        {
            throw new InvalidOperationException(
                $"powercfg /setactive falhou (exit={setActive.ExitCode}): {setActive.StdErr.Trim()}");
        }

        // Força min/max processor state = 100% no plano ativo
        await _runner.RunAsync("powercfg",
            new[] { "/setacvalueindex", targetGuid, ProcessorSubGuid, MinProcessorState, "100" }, ct)
            .ConfigureAwait(false);
        await _runner.RunAsync("powercfg",
            new[] { "/setacvalueindex", targetGuid, ProcessorSubGuid, MaxProcessorState, "100" }, ct)
            .ConfigureAwait(false);
        await _runner.RunAsync("powercfg",
            new[] { "/setactive", targetGuid }, ct).ConfigureAwait(false);

        // Validação honesta: confirmar que é o plano agora ativo
        var verify = await _runner.RunAsync("powercfg",
            new[] { "/getactivescheme" }, ct).ConfigureAwait(false);
        var (activeGuid, activeName) = PowerPlanDetector.ParseActiveScheme(verify.StdOut);
        if (!string.Equals(activeGuid, targetGuid, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"powercfg reportou sucesso, mas após aplicar o plano ativo ainda é '{activeName}' " +
                $"({activeGuid}). Algum policy/OEM service está sobrescrevendo.");
        }
    }

    public async Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(snapshotJson);
        var previous = doc.RootElement.TryGetProperty("activeGuid", out var p) ? p.GetString() : null;
        if (!string.IsNullOrWhiteSpace(previous))
        {
            await _runner.RunAsync("powercfg", new[] { "/setactive", previous }, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Escolhe o melhor GUID disponível:
    /// 1. Se Ultimate já existe no /list → usa
    /// 2. Se não, tenta -duplicatescheme Ultimate → usa
    /// 3. Se duplicate falha (Home), procura plano OEM "máxima performance" pelo nome
    /// 4. Se nada → High Performance clássico (sempre presente)
    /// </summary>
    private async Task<string?> ResolveTargetGuidAsync(CancellationToken ct)
    {
        var list = await _runner.RunAsync("powercfg", new[] { "/list" }, ct).ConfigureAwait(false);

        // 1. Ultimate já existe?
        if (list.StdOut.Contains(UltimateGuid, StringComparison.OrdinalIgnoreCase))
        {
            return UltimateGuid;
        }

        // 2. Tenta duplicar Ultimate (requer Pro/Enterprise)
        var dup = await _runner.RunAsync("powercfg",
            new[] { "-duplicatescheme", UltimateGuid }, ct).ConfigureAwait(false);
        if (dup.Success)
        {
            // Após duplicate, Ultimate tem um novo GUID por cópia; releia
            var list2 = await _runner.RunAsync("powercfg", new[] { "/list" }, ct).ConfigureAwait(false);
            var duplicated = FindGuidWithOptimalName(list2.StdOut);
            if (duplicated is not null)
            {
                return duplicated;
            }
            if (list2.StdOut.Contains(UltimateGuid, StringComparison.OrdinalIgnoreCase))
            {
                return UltimateGuid;
            }
        }

        // 3. Plano OEM com nome "Desempenho Máximo", "Ultimate", etc. — já otimizado
        var oemGuid = FindGuidWithOptimalName(list.StdOut);
        if (oemGuid is not null)
        {
            return oemGuid;
        }

        // 4. High Performance clássico (presente em todas as edições)
        if (list.StdOut.Contains(HighPerfGuid, StringComparison.OrdinalIgnoreCase))
        {
            return HighPerfGuid;
        }

        return null;
    }

    /// <summary>
    /// Procura no output do <c>powercfg /list</c> um plano cujo nome casa com
    /// os tokens "optimal" (Desempenho Máximo, Ultimate, etc.) e retorna seu GUID.
    /// </summary>
    internal static string? FindGuidWithOptimalName(string powercfgList)
    {
        foreach (var raw in powercfgList.Split('\n'))
        {
            var line = raw.TrimEnd('\r').Trim();
            if (!PowerPlanDetector.IsOptimalByName(ExtractName(line)))
            {
                continue;
            }
            var guid = ExtractGuid(line);
            if (guid is not null)
            {
                return guid;
            }
        }
        return null;
    }

    private static string? ExtractGuid(string line)
    {
        foreach (var token in line.Split(' ', '\t', ':'))
        {
            if (Guid.TryParse(token, out var g))
            {
                return g.ToString();
            }
        }
        return null;
    }

    private static string ExtractName(string line)
    {
        var open = line.LastIndexOf('(');
        var close = line.LastIndexOf(')');
        return (open >= 0 && close > open) ? line[(open + 1)..close] : string.Empty;
    }
}
