using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Games.Profiles;

/// <summary>
/// Apex Legends (Steam App ID 1172470). Configs de vídeo em
/// <c>%USERPROFILE%\Saved Games\Respawn\Apex\local\videoconfig.txt</c> — formato
/// chave-valor entre aspas, uma linha por setting.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ApexGameProfile : IGameProfile
{
    public string Id => "apex";
    public string DisplayName => "Apex Legends";
    public GameStoreVendor Vendor => GameStoreVendor.Steam;
    public bool IsReadOnlyProfile => false;

    private const string AppId = "1172470";

    private static readonly (string Key, string Value, string Why)[] Recommendations =
    [
        ("setting.mat_vsync_mode", "0", "Desabilita VSync (usar cap externo)"),
        ("setting.mat_backbuffer_count", "1", "Menor latência de frame"),
        ("setting.particle_cpu_level", "0", "Partículas em baixa"),
        ("setting.cl_gib_allow", "0", "Desabilita gibs"),
    ];

    private readonly SteamLibraryLocator _steam;

    public ApexGameProfile(SteamLibraryLocator steam) => _steam = steam;

    public Task<DetectedGame?> DetectAsync(CancellationToken ct = default)
    {
        var installPath = _steam.FindGameInstallPath(AppId);
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var videoCfg = Path.Combine(userProfile, "Saved Games", "Respawn", "Apex", "local", "videoconfig.txt");

        if (installPath is null && !File.Exists(videoCfg))
        {
            return Task.FromResult<DetectedGame?>(null);
        }

        return Task.FromResult<DetectedGame?>(new DetectedGame(
            Id, DisplayName, Vendor, installPath,
            ExecutablePaths: Array.Empty<string>(),
            ConfigFilePaths: new[] { videoCfg }));
    }

    public Task<IReadOnlyList<GameTweak>> GetTweaksAsync(DetectedGame game, CancellationToken ct = default)
    {
        var current = ReadSettings(game.ConfigFilePaths[0]);
        var list = Recommendations
            .Select(r => new GameTweak(r.Key, current.GetValueOrDefault(r.Key), r.Value, r.Why))
            .ToList();
        return Task.FromResult<IReadOnlyList<GameTweak>>(list);
    }

    public async Task<string> CaptureSnapshotAsync(DetectedGame game, CancellationToken ct = default)
    {
        var path = game.ConfigFilePaths[0];
        var contents = File.Exists(path)
            ? await File.ReadAllTextAsync(path, ct).ConfigureAwait(false)
            : null;
        return JsonSerializer.Serialize(new { path, existed = contents != null, contents });
    }

    public async Task ApplyAsync(DetectedGame game, CancellationToken ct = default)
    {
        var path = game.ConfigFilePaths[0];
        if (!File.Exists(path))
        {
            throw new InvalidOperationException(
                $"videoconfig.txt não existe em {path}. Abra o jogo uma vez antes de aplicar tweaks.");
        }

        var lines = (await File.ReadAllLinesAsync(path, ct).ConfigureAwait(false)).ToList();
        foreach (var (key, value, _) in Recommendations)
        {
            var idx = lines.FindIndex(l => l.Contains($"\"{key}\"", StringComparison.OrdinalIgnoreCase));
            var newLine = $"\t\"{key}\"\t\t\"{value}\"";
            if (idx >= 0)
            {
                lines[idx] = newLine;
            }
            else
            {
                // Apex usa bloco VideoConfig { ... }; inserir antes do '}' final.
                var closeBrace = lines.FindLastIndex(l => l.Trim() == "}");
                if (closeBrace >= 0)
                {
                    lines.Insert(closeBrace, newLine);
                }
                else
                {
                    lines.Add(newLine);
                }
            }
        }
        await File.WriteAllLinesAsync(path, lines, ct).ConfigureAwait(false);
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

    private static Dictionary<string, string> ReadSettings(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path))
        {
            return result;
        }
        foreach (var line in File.ReadLines(path))
        {
            var parts = System.Text.RegularExpressions.Regex.Matches(line, "\"([^\"]+)\"");
            if (parts.Count >= 2)
            {
                result[parts[0].Groups[1].Value] = parts[1].Groups[1].Value;
            }
        }
        return result;
    }
}
