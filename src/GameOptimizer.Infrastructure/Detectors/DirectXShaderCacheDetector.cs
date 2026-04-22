using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Mede o tamanho total dos caches de shader. Se &lt; 50 MB, considera "Optimal"
/// (nada pra limpar agora). Caso contrário, fica como "Recommended" — não é
/// que esteja estragado, mas limpar força a reconstrução quando houver patch.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DirectXShaderCacheDetector : IRuleDetector
{
    public string RuleId => "directx_shader_cache_clean";

    private const long ThresholdBytes = 50L * 1024 * 1024;

    private static readonly string[] CachePaths =
    [
        @"%LOCALAPPDATA%\D3DSCache",
        @"%LOCALAPPDATA%\NVIDIA\DXCache",
        @"%LOCALAPPDATA%\NVIDIA\GLCache",
        @"%LOCALAPPDATA%\AMD\DxCache",
        @"%LOCALAPPDATA%\AMD\GLCache",
        @"%PROGRAMDATA%\NVIDIA Corporation\NV_Cache",
    ];

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        long total = 0;
        var count = 0;
        foreach (var raw in CachePaths)
        {
            var path = Environment.ExpandEnvironmentVariables(raw);
            if (!Directory.Exists(path))
            {
                continue;
            }
            count++;
            try
            {
                total += Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                    .Sum(f => new FileInfo(f).Length);
            }
#pragma warning disable CA1031
            catch
#pragma warning restore CA1031
            {
                // sem permissão ou pasta desapareceu
            }
        }

        var summary = $"{count} pasta(s) · {total / 1024.0 / 1024.0:F1} MB";
        return Task.FromResult(total < ThresholdBytes
            ? new DiagnosticFinding(rule, DetectionState.Optimal, currentValue: summary)
            : new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: summary,
                desiredValue: "limpar cache (reconstruído no próximo boot do jogo)"));
    }
}
