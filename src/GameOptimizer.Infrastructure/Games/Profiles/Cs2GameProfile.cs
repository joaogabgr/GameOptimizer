using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Games.Profiles;

/// <summary>
/// Counter-Strike 2 (Steam App ID 730). Tweaks via <c>autoexec.cfg</c> em
/// <c>&lt;install&gt;\game\csgo\cfg\autoexec.cfg</c>.
/// Se o arquivo não existe, é criado com linha <c>exec autoexec</c> implícita
/// (Source 2 executa autoexec.cfg automaticamente se presente em cfg\).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class Cs2GameProfile : IGameProfile
{
    public string Id => "cs2";
    public string DisplayName => "Counter-Strike 2";
    public GameStoreVendor Vendor => GameStoreVendor.Steam;
    public bool IsReadOnlyProfile => false;

    private const string AppId = "730";

    private static readonly (string Key, string Value, string Why)[] Recommendations =
    [
        ("fps_max", "0", "Remove cap interno da engine"),
        ("fps_max_ui", "120", "Limita FPS da interface pra economizar GPU"),
        ("cl_interp", "0", "Menor interp → hitreg mais preciso"),
        ("cl_interp_ratio", "1", "Casado com cl_interp"),
        ("rate", "786432", "Máximo suportado pelo matchmaking"),
        ("r_drawtracers_firstperson", "0", "Reduz clutter visual em primeira pessoa"),
        ("cl_enhanced_player_contrast", "0", "Desliga contraste de jogadores (NFreg: +~15% FPS em 1% low)"),
        ("mat_vsync", "0", "VSync off - essencial para baixa latência competitiva"),
        ("mat_triplebuffered", "0", "Desabilita triple buffer - tira ~1 frame de latência"),
    ];

    private readonly SteamLibraryLocator _steam;

    public Cs2GameProfile(SteamLibraryLocator steam) => _steam = steam;

    public Task<DetectedGame?> DetectAsync(CancellationToken ct = default)
    {
        var installPath = _steam.FindGameInstallPath(AppId);
        if (installPath is null)
        {
            return Task.FromResult<DetectedGame?>(null);
        }

        var exe = Path.Combine(installPath, "game", "bin", "win64", "cs2.exe");
        var cfg = Path.Combine(installPath, "game", "csgo", "cfg", "autoexec.cfg");

        return Task.FromResult<DetectedGame?>(new DetectedGame(
            Id, DisplayName, Vendor, installPath,
            ExecutablePaths: File.Exists(exe) ? new[] { exe } : Array.Empty<string>(),
            ConfigFilePaths: new[] { cfg }));
    }

    public Task<IReadOnlyList<GameTweak>> GetTweaksAsync(DetectedGame game, CancellationToken ct = default)
    {
        var cfgPath = game.ConfigFilePaths[0];
        var current = ReadCurrentValues(cfgPath);
        var tweaks = Recommendations
            .Select(r => new GameTweak(r.Key, current.GetValueOrDefault(r.Key), r.Value, r.Why))
            .ToList();
        return Task.FromResult<IReadOnlyList<GameTweak>>(tweaks);
    }

    public async Task<string> CaptureSnapshotAsync(DetectedGame game, CancellationToken ct = default)
    {
        var cfgPath = game.ConfigFilePaths[0];
        var contents = File.Exists(cfgPath)
            ? await File.ReadAllTextAsync(cfgPath, ct).ConfigureAwait(false)
            : null;
        return JsonSerializer.Serialize(new { path = cfgPath, existed = contents != null, contents });
    }

    public async Task ApplyAsync(DetectedGame game, CancellationToken ct = default)
    {
        var cfgPath = game.ConfigFilePaths[0];
        var dir = Path.GetDirectoryName(cfgPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var existing = File.Exists(cfgPath)
            ? (await File.ReadAllLinesAsync(cfgPath, ct).ConfigureAwait(false)).ToList()
            : new List<string>();

        foreach (var (key, value, why) in Recommendations)
        {
            var idx = existing.FindIndex(l => TrimComment(l).StartsWith(key + " ", StringComparison.OrdinalIgnoreCase)
                                           || TrimComment(l).Equals(key, StringComparison.OrdinalIgnoreCase));
            var newLine = $"{key} {value} // GameOptimizer: {why}";
            if (idx >= 0)
            {
                existing[idx] = newLine;
            }
            else
            {
                existing.Add(newLine);
            }
        }

        await File.WriteAllLinesAsync(cfgPath, existing, ct).ConfigureAwait(false);
    }

    public async Task RevertAsync(DetectedGame game, string snapshotJson, CancellationToken ct = default)
    {
        using var doc = JsonDocument.Parse(snapshotJson);
        var path = doc.RootElement.GetProperty("path").GetString()!;
        var existed = doc.RootElement.GetProperty("existed").GetBoolean();
        if (!existed)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            return;
        }
        var contents = doc.RootElement.GetProperty("contents").GetString() ?? string.Empty;
        await File.WriteAllTextAsync(path, contents, ct).ConfigureAwait(false);
    }

    private static Dictionary<string, string> ReadCurrentValues(string cfgPath)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(cfgPath))
        {
            return result;
        }

        foreach (var raw in File.ReadLines(cfgPath))
        {
            var line = TrimComment(raw).Trim();
            if (line.Length == 0)
            {
                continue;
            }
            var firstSpace = line.IndexOf(' ', StringComparison.Ordinal);
            if (firstSpace < 0)
            {
                continue;
            }
            var key = line[..firstSpace];
            var value = line[(firstSpace + 1)..].Trim().Trim('"');
            result[key] = value;
        }
        return result;
    }

    private static string TrimComment(string line)
    {
        var idx = line.IndexOf("//", StringComparison.Ordinal);
        return idx >= 0 ? line[..idx] : line;
    }
}
