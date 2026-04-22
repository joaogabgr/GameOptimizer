using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Desliga Xbox Game Bar e captura associada (MSIX background + GameDVR).
/// Complementa o <c>GameDvrApplier</c> cobrindo também o app Xbox Game Bar em si.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class XboxGameBarOffApplier : IRuleApplier
{
    public string RuleId => "xbox_gamebar_off";

    internal const string GameBarKey = @"Software\Microsoft\GameBar";
    internal const string UseNexusKey = "UseNexusForGameBarEnabled";

    internal const string GameDvrKey = @"Software\Microsoft\Windows\CurrentVersion\GameDVR";
    internal const string AppCaptureEnabled = "AppCaptureEnabled";

    internal const string SystemGameConfigKey = @"System\GameConfigStore";
    internal const string GameDvrEnabled = "GameDVR_Enabled";

    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    public XboxGameBarOffApplier(IRegistryReader reader, IRegistryWriter writer)
    {
        _reader = reader;
        _writer = writer;
    }

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var snap = new RegistrySnapshot(
        [
            RegistrySnapshotHelper.CaptureDword(_reader, RegistryHive.CurrentUser, GameBarKey, UseNexusKey),
            RegistrySnapshotHelper.CaptureDword(_reader, RegistryHive.CurrentUser, GameDvrKey, AppCaptureEnabled),
            RegistrySnapshotHelper.CaptureDword(_reader, RegistryHive.CurrentUser, SystemGameConfigKey, GameDvrEnabled),
        ]);
        return Task.FromResult(JsonSerializer.Serialize(snap));
    }

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        _writer.WriteDword(RegistryHive.CurrentUser, GameBarKey, UseNexusKey, 0);
        _writer.WriteDword(RegistryHive.CurrentUser, GameDvrKey, AppCaptureEnabled, 0);
        _writer.WriteDword(RegistryHive.CurrentUser, SystemGameConfigKey, GameDvrEnabled, 0);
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
