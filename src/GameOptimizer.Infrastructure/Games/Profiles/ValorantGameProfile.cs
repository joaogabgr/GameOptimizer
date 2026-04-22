using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Games.Profiles;

/// <summary>
/// Valorant (Riot Vanguard). **Read-only**: Vanguard é anticheat kernel-level
/// extremamente sensível a modificações nos arquivos do jogo. O profile apenas
/// detecta a instalação e retorna recomendações em texto — qualquer aplicação
/// automática em configs do Valorant pode disparar detecção de cheat.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ValorantGameProfile : IGameProfile
{
    public string Id => "valorant";
    public string DisplayName => "Valorant";
    public GameStoreVendor Vendor => GameStoreVendor.Riot;
    public bool IsReadOnlyProfile => true;

    private static readonly (string Key, string Recommendation)[] Advice =
    [
        ("bUseVSync", "False"),
        ("bUseDynamicResolution", "False"),
        ("MaxFPSAlwaysFG", "0"),
        ("GlobalSoundQuality", "0"),
    ];

    private readonly IRegistryReader _registry;

    public ValorantGameProfile(IRegistryReader registry) => _registry = registry;

    public Task<DetectedGame?> DetectAsync(CancellationToken ct = default)
    {
        // Riot Vanguard registra um UninstallString. Ausente em maioria dos PCs sem VALORANT.
        var vanguard = _registry.KeyExists(
            RegistryHive.LocalMachine,
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Riot Vanguard");

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var configDir = Path.Combine(local, "VALORANT", "Saved", "Config");

        if (!vanguard && !Directory.Exists(configDir))
        {
            return Task.FromResult<DetectedGame?>(null);
        }

        return Task.FromResult<DetectedGame?>(new DetectedGame(
            Id, DisplayName, Vendor,
            InstallPath: Directory.Exists(configDir) ? configDir : null,
            ExecutablePaths: Array.Empty<string>(),
            ConfigFilePaths: Array.Empty<string>()));
    }

    public Task<IReadOnlyList<GameTweak>> GetTweaksAsync(DetectedGame game, CancellationToken ct = default)
    {
        var tweaks = Advice
            .Select(a => new GameTweak(
                a.Key, CurrentValue: null, RecommendedValue: a.Recommendation,
                Rationale: "Ajustar manualmente no menu de configurações — Vanguard bloqueia edição de arquivos"))
            .ToList();
        return Task.FromResult<IReadOnlyList<GameTweak>>(tweaks);
    }

    public Task<string> CaptureSnapshotAsync(DetectedGame game, CancellationToken ct = default)
        => Task.FromResult("{}");

    public Task ApplyAsync(DetectedGame game, CancellationToken ct = default)
        => throw new InvalidOperationException(
            "Valorant é read-only. Vanguard bloqueia modificação de configs externamente.");

    public Task RevertAsync(DetectedGame game, string snapshotJson, CancellationToken ct = default)
        => Task.CompletedTask;
}
