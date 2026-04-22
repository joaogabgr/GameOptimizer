using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Desabilita Fullscreen Optimizations (FSO) do Win10/11 para cada .exe de
/// jogo detectado. Isso força fullscreen exclusivo tradicional — reduz
/// latência de input e stutter em jogos DX9/DX11.
///
/// <para>Mecanismo: registry <c>HKCU\...\AppCompatFlags\Layers</c>, valor
/// do tipo REG_SZ com o path do .exe como nome, contendo a flag
/// <c>DISABLEDXMAXIMIZEDWINDOWEDMODE</c>. É a mesma coisa que fazer
/// clique direito no .exe → Propriedades → Compatibilidade → Desabilitar
/// otimizações de tela cheia.</para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class FullscreenExclusiveModeApplier : IRuleApplier
{
    public string RuleId => "fullscreen_exclusive_mode";

    internal const string KeyPath = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
    internal const string DesiredFlags = "~ DISABLEDXMAXIMIZEDWINDOWEDMODE";

    private readonly IEnumerable<IGameProfile> _profiles;
    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    public FullscreenExclusiveModeApplier(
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
            // Preserva flags anteriores se houver, anexando a nossa
            var existing = _reader.ReadString(RegistryHive.CurrentUser, KeyPath, exe) ?? string.Empty;
            var merged = MergeFlags(existing);
            _writer.WriteString(RegistryHive.CurrentUser, KeyPath, exe, merged);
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

    internal static string MergeFlags(string existing)
    {
        if (string.IsNullOrWhiteSpace(existing))
        {
            return DesiredFlags;
        }
        if (existing.Contains("DISABLEDXMAXIMIZEDWINDOWEDMODE", StringComparison.OrdinalIgnoreCase))
        {
            return existing;
        }
        // Formato oficial começa com "~" então concatenar com espaço
        return existing.TrimEnd() + " DISABLEDXMAXIMIZEDWINDOWEDMODE";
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
                // ignora profile que falhou
            }
        }
        return exes;
    }
}
