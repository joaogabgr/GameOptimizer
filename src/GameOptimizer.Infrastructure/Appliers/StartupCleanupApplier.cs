using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers;

/// <summary>
/// Desabilita entradas de auto-start conhecidas como bloat nas chaves
/// <c>HKCU\...\Run</c> e <c>HKLM\...\Run</c>. O whitelist embarcado
/// (<c>StartupBloatDefinitions.json</c>) casa por substring case-insensitive
/// no nome do valor. Snapshot preserva hive + path + valueName + valueData
/// para permitir revert 100%.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class StartupCleanupApplier : IRuleApplier
{
    public string RuleId => "cleanup_startup";

    private static readonly (RegistryHive Hive, string Path)[] Locations =
    [
        (RegistryHive.CurrentUser,  @"Software\Microsoft\Windows\CurrentVersion\Run"),
        (RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run"),
    ];

    private static readonly Lazy<IReadOnlyList<BloatDefinition>> Definitions = new(LoadDefinitions);

    private readonly IRegistryReader _reader;
    private readonly IRegistryWriter _writer;

    public StartupCleanupApplier(IRegistryReader reader, IRegistryWriter writer)
    {
        _reader = reader;
        _writer = writer;
    }

    public Task<string> CaptureSnapshotAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        var entries = FindMatches();
        var snapshot = new StartupSnapshot(entries);
        return Task.FromResult(JsonSerializer.Serialize(snapshot));
    }

    public Task ApplyAsync(OptimizationRule rule, CancellationToken ct = default)
    {
        foreach (var entry in FindMatches())
        {
            _writer.DeleteValue(entry.Hive, entry.Path, entry.ValueName);
        }
        return Task.CompletedTask;
    }

    public Task RevertAsync(OptimizationRule rule, string snapshotJson, CancellationToken ct = default)
    {
        var snapshot = JsonSerializer.Deserialize<StartupSnapshot>(snapshotJson)
                       ?? new StartupSnapshot(Array.Empty<CapturedEntry>());
        foreach (var entry in snapshot.Entries)
        {
            if (!string.IsNullOrEmpty(entry.ValueData))
            {
                _writer.WriteString(entry.Hive, entry.Path, entry.ValueName, entry.ValueData);
            }
        }
        return Task.CompletedTask;
    }

    private List<CapturedEntry> FindMatches()
    {
        var results = new List<CapturedEntry>();
        var defs = Definitions.Value;

        foreach (var (hive, path) in Locations)
        {
            if (!_reader.KeyExists(hive, path))
            {
                continue;
            }
            foreach (var name in _reader.GetValueNames(hive, path))
            {
                if (!defs.Any(d => name.Contains(d.Match, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
                var data = _reader.ReadString(hive, path, name) ?? string.Empty;
                results.Add(new CapturedEntry(hive, path, name, data));
            }
        }
        return results;
    }

    private static IReadOnlyList<BloatDefinition> LoadDefinitions()
    {
        var asm = Assembly.GetExecutingAssembly();
        var resourceName = asm.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("StartupBloatDefinitions.json", StringComparison.Ordinal))
            ?? throw new InvalidOperationException("StartupBloatDefinitions.json não embarcado.");
        using var stream = asm.GetManifestResourceStream(resourceName)!;
        var list = JsonSerializer.Deserialize<List<BloatDefinition>>(stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? new List<BloatDefinition>();
        return list;
    }

    internal sealed record BloatDefinition(string Match, string Label);

    private sealed record CapturedEntry(RegistryHive Hive, string Path, string ValueName, string ValueData);

    private sealed record StartupSnapshot(IReadOnlyList<CapturedEntry> Entries);
}
