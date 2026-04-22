using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Garante Windows Game Mode ativado: AllowAutoGameMode=1 e AutoGameModeEnabled=1.
/// Quando ativo, o Windows reprioriza CPU/GPU pro jogo em primeiro plano e
/// evita atualizações automáticas/reboots durante a sessão.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class GameModeOnApplier : IRuleApplier
{
    public string RuleId => "game_mode_on";

    internal const string KeyPath = @"Software\Microsoft\GameBar";
    internal const string AutoEnabled = "AutoGameModeEnabled";
    internal const string AllowAuto = "AllowAutoGameMode";

    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    public GameModeOnApplier(IRegistryReader reader, IRegistryWriter writer)
    {
        _reader = reader;
        _writer = writer;
    }

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var snap = new RegistrySnapshot(
        [
            RegistrySnapshotHelper.CaptureDword(_reader, RegistryHive.CurrentUser, KeyPath, AutoEnabled),
            RegistrySnapshotHelper.CaptureDword(_reader, RegistryHive.CurrentUser, KeyPath, AllowAuto),
        ]);
        return Task.FromResult(JsonSerializer.Serialize(snap));
    }

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        _writer.WriteDword(RegistryHive.CurrentUser, KeyPath, AutoEnabled, 1);
        _writer.WriteDword(RegistryHive.CurrentUser, KeyPath, AllowAuto, 1);
        return Task.CompletedTask;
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
}
