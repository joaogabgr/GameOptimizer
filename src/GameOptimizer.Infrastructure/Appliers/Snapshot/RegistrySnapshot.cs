namespace GameOptimizer.Infrastructure.Appliers.Snapshot;

/// <summary>
/// Snapshot genérico de múltiplos valores de registro, serializável em JSON.
/// </summary>
public sealed record RegistrySnapshot(IReadOnlyList<RegistrySnapshotEntry> Entries);

public sealed record RegistrySnapshotEntry(
    string Hive,
    string SubKey,
    string ValueName,
    string? Kind,
    int? DwordValue,
    string? StringValue,
    bool Existed);
