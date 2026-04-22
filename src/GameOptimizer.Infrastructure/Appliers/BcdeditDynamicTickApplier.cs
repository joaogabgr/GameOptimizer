using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// <c>bcdedit /set disabledynamictick yes</c> — desabilita o tick dinâmico
/// do kernel, resultando em um comportamento de timer mais determinístico.
/// Recomendado em desktops gamer; em notebooks pode aumentar consumo ocioso.
/// Revert usa <c>/deletevalue disabledynamictick</c> (volta ao default = no).
/// </summary>
public sealed class BcdeditDynamicTickApplier : IRuleApplier
{
    public string RuleId => "bcdedit_dynamic_tick_off";

    private readonly IProcessRunner _runner;

    public BcdeditDynamicTickApplier(IProcessRunner runner) => _runner = runner;

    public async Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync("bcdedit", new[] { "/enum", "{current}" }, ct).ConfigureAwait(false);
        var previous = ParseDynamicTick(result.StdOut); // "Yes", "No", ou null (não setado)
        return JsonSerializer.Serialize(new { previous });
    }

    public async Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var result = await _runner.RunAsync(
            "bcdedit",
            new[] { "/set", "disabledynamictick", "yes" },
            ct).ConfigureAwait(false);

        if (!result.Success)
        {
            throw new InvalidOperationException($"bcdedit falhou ({result.ExitCode}): {result.StdErr.Trim()}");
        }
    }

    public async Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(snapshotJson);
        var previous = doc.RootElement.TryGetProperty("previous", out var p) ? p.GetString() : null;

        // Default Windows: sem entry no BCD → dynamic tick ATIVO (equivale a "no").
        // Se antes estava "No" ou inexistente → deletevalue
        // Se antes estava "Yes" → já estava setado, mantém
        if (string.IsNullOrEmpty(previous) || previous.Equals("No", StringComparison.OrdinalIgnoreCase))
        {
            await _runner.RunAsync(
                "bcdedit",
                new[] { "/deletevalue", "disabledynamictick" }, ct).ConfigureAwait(false);
        }
        else
        {
            await _runner.RunAsync(
                "bcdedit",
                new[] { "/set", "disabledynamictick", "yes" }, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Saída do <c>bcdedit /enum {current}</c> pode conter:
    /// <c>disabledynamictick       Yes</c>. Se a linha não existe, o setting
    /// não foi alterado (default = Windows gerencia = no).
    /// </summary>
    internal static string? ParseDynamicTick(string bcdOutput)
    {
        foreach (var line in bcdOutput.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("disabledynamictick", StringComparison.OrdinalIgnoreCase))
            {
                var parts = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                return parts.Length >= 2 ? parts[1] : null;
            }
        }
        return null;
    }
}
