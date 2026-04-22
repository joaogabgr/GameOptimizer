using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Apaga caches de shader do DirectX (D3D, NVIDIA DXCache, AMD ShaderCache).
/// O cache é reconstruído no primeiro boot do jogo após a limpeza — útil
/// quando patches de jogo/driver deixam entries obsoletas que causam stutter
/// ou crash no carregamento.
///
/// <para>Não é reversível (é uma operação one-shot destrutiva — mas o cache
/// não contém dados do usuário, só binários de shader compilados).</para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DirectXShaderCacheClearApplier : IRuleApplier
{
    public string RuleId => "directx_shader_cache_clean";

    private static readonly string[] CandidatePaths =
    [
        @"%LOCALAPPDATA%\D3DSCache",
        @"%LOCALAPPDATA%\NVIDIA\DXCache",
        @"%LOCALAPPDATA%\NVIDIA\GLCache",
        @"%LOCALAPPDATA%\AMD\DxCache",
        @"%LOCALAPPDATA%\AMD\GLCache",
        @"%PROGRAMDATA%\NVIDIA Corporation\NV_Cache",
    ];

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
        => Task.FromResult("{\"note\":\"shader cache clean não é reversível\"}");

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        foreach (var raw in CandidatePaths)
        {
            ct.ThrowIfCancellationRequested();
            var path = Environment.ExpandEnvironmentVariables(raw);
            TryDeleteContents(path);
        }
        return Task.CompletedTask;
    }

    public Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        // Não reversível — o cache é reconstruído automaticamente pelo driver/jogo.
        return Task.CompletedTask;
    }

    private static void TryDeleteContents(string dir)
    {
        if (!Directory.Exists(dir))
        {
            return;
        }
        try
        {
            foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                try { File.Delete(file); }
#pragma warning disable CA1031
                catch { /* arquivos em uso — tudo bem, ficam pra próxima */ }
#pragma warning restore CA1031
            }
        }
#pragma warning disable CA1031
        catch { /* sem permissão ou pasta desapareceu */ }
#pragma warning restore CA1031
    }
}
