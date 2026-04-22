using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Games.Profiles;

/// <summary>
/// Fortnite (Epic). Configs em
/// <c>%LOCALAPPDATA%\FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini</c>.
/// Detecção via existência desse diretório — Epic guarda o path exato em vários lugares
/// diferentes entre versões, então detectar via config-dir é mais estável que ler manifesto.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class FortniteGameProfile : IGameProfile
{
    public string Id => "fortnite";
    public string DisplayName => "Fortnite";
    public GameStoreVendor Vendor => GameStoreVendor.EpicGames;
    public bool IsReadOnlyProfile => false;

    /// <summary>(Section, Key, Value, Why)</summary>
    private static readonly (string Section, string Key, string Value, string Why)[] Tweaks =
    [
        ("/Script/FortniteGame.FortGameUserSettings", "FrameRateLimit", "240.000000", "Cap alto de FPS"),
        ("/Script/FortniteGame.FortGameUserSettings", "PreferredRefreshRate", "240", "Taxa preferida"),
        ("/Script/Engine.Engine", "bSmoothFrameRate", "false", "Desliga suavização de framerate"),
        ("SystemSettings", "r.VolumetricFog", "0", "Desliga névoa volumétrica (ganho de FPS)"),
        ("SystemSettings", "r.RHICmdBypass", "0", "Melhor paralelismo de render"),
    ];

    public Task<DetectedGame?> DetectAsync(CancellationToken ct = default)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var configDir = Path.Combine(local, "FortniteGame", "Saved", "Config", "WindowsClient");
        if (!Directory.Exists(configDir))
        {
            return Task.FromResult<DetectedGame?>(null);
        }

        var gameUser = Path.Combine(configDir, "GameUserSettings.ini");
        var engine = Path.Combine(configDir, "Engine.ini");

        return Task.FromResult<DetectedGame?>(new DetectedGame(
            Id, DisplayName, Vendor, configDir,
            ExecutablePaths: Array.Empty<string>(),
            ConfigFilePaths: new[] { gameUser, engine }));
    }

    public Task<IReadOnlyList<GameTweak>> GetTweaksAsync(DetectedGame game, CancellationToken ct = default)
    {
        var gameUser = IniFile.Load(game.ConfigFilePaths[0]);
        var engine = IniFile.Load(game.ConfigFilePaths[1]);

        var list = new List<GameTweak>();
        foreach (var (section, key, value, why) in Tweaks)
        {
            var file = ChooseFile(section, gameUser, engine);
            var current = file.Get(section, key);
            list.Add(new GameTweak($"[{section}] {key}", current, value, why));
        }
        return Task.FromResult<IReadOnlyList<GameTweak>>(list);
    }

    public async Task<string> CaptureSnapshotAsync(DetectedGame game, CancellationToken ct = default)
    {
        var snap = new Dictionary<string, string?>();
        foreach (var path in game.ConfigFilePaths)
        {
            snap[path] = File.Exists(path)
                ? await File.ReadAllTextAsync(path, ct).ConfigureAwait(false)
                : null;
        }
        return JsonSerializer.Serialize(snap);
    }

    public async Task ApplyAsync(DetectedGame game, CancellationToken ct = default)
    {
        var gameUser = IniFile.Load(game.ConfigFilePaths[0]);
        var engine = IniFile.Load(game.ConfigFilePaths[1]);

        foreach (var (section, key, value, _) in Tweaks)
        {
            var file = ChooseFile(section, gameUser, engine);
            file.Set(section, key, value);
        }

        await gameUser.SaveAsync(game.ConfigFilePaths[0], ct).ConfigureAwait(false);
        await engine.SaveAsync(game.ConfigFilePaths[1], ct).ConfigureAwait(false);
    }

    public async Task RevertAsync(DetectedGame game, string snapshotJson, CancellationToken ct = default)
    {
        var snap = JsonSerializer.Deserialize<Dictionary<string, string?>>(snapshotJson)
                   ?? throw new InvalidOperationException("Snapshot inválido.");
        foreach (var (path, contents) in snap)
        {
            if (contents is null)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            else
            {
                await File.WriteAllTextAsync(path, contents, ct).ConfigureAwait(false);
            }
        }
    }

    /// <summary>GameUserSettings tem sections do FortGame; Engine.ini tem [SystemSettings] e [/Script/Engine.Engine].</summary>
    private static IniFile ChooseFile(string section, IniFile gameUser, IniFile engine) =>
        section.StartsWith("/Script/FortniteGame", StringComparison.OrdinalIgnoreCase)
            ? gameUser
            : engine;
}
