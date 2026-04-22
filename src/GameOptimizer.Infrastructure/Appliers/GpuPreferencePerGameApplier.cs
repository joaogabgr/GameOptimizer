using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Força GPU discreta ("High Performance") para cada .exe de jogo detectado
/// via registry <c>HKCU\Software\Microsoft\DirectX\UserGpuPreferences</c>.
/// É o mesmo mecanismo que Windows → Settings → Graphics expõe, mas aplicado
/// em lote para todos os jogos que o <see cref="IGameProfile"/> encontrar.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class GpuPreferencePerGameApplier : IRuleApplier
{
    public string RuleId => "gpu_preference_per_game";

    internal const string KeyPath = @"Software\Microsoft\DirectX\UserGpuPreferences";
    // GpuPreference=2 = High Performance, 1 = Power Saving, 0 = System default
    internal const string DesiredValue = "GpuPreference=2;";

    private readonly IEnumerable<IGameProfile> _profiles;
    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    public GpuPreferencePerGameApplier(
        IEnumerable<IGameProfile> profiles,
        IRegistryReader reader,
        IRegistryWriter writer)
    {
        _profiles = profiles;
        _reader = reader;
        _writer = writer;
    }

    public async Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var entries = new List<RegistrySnapshotEntry>();
        foreach (var exe in await CollectExesAsync(ct).ConfigureAwait(false))
        {
            entries.Add(RegistrySnapshotHelper.CaptureString(_reader, RegistryHive.CurrentUser, KeyPath, exe));
        }
        return JsonSerializer.Serialize(new RegistrySnapshot(entries));
    }

    public async Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        foreach (var exe in await CollectExesAsync(ct).ConfigureAwait(false))
        {
            _writer.WriteString(RegistryHive.CurrentUser, KeyPath, exe, DesiredValue);
        }
    }

    public Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        var snap = JsonSerializer.Deserialize<RegistrySnapshot>(snapshotJson)
                   ?? throw new InvalidOperationException("Snapshot inválido.");
        foreach (var entry in snap.Entries)
        {
            RegistrySnapshotHelper.Restore(_writer, entry);
        }
        return Task.CompletedTask;
    }

    private async Task<IReadOnlyList<string>> CollectExesAsync(CancellationToken ct)
    {
        var exes = new List<string>();
        foreach (var profile in _profiles)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var game = await profile.DetectAsync(ct).ConfigureAwait(false);
                if (game is null)
                {
                    continue;
                }
                exes.AddRange(game.ExecutablePaths.Where(File.Exists));
            }
#pragma warning disable CA1031
            catch
#pragma warning restore CA1031
            {
                // profile falhou silenciosamente — ignora esse jogo
            }
        }
        return exes;
    }
}
