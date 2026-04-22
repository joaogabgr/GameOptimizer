using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Appliers.Snapshot;

/// <summary>
/// Helpers para reduzir boilerplate em appliers de registro. Cada
/// <see cref="RegistrySnapshotEntry"/> contém tudo que precisamos pra reverter
/// a mudança ao estado anterior (incluindo o caso em que o valor não existia).
/// </summary>
public static class RegistrySnapshotHelper
{
    public static RegistrySnapshotEntry CaptureDword(
        IRegistryReader reader, RegistryHive hive, string subKey, string valueName)
    {
        var current = reader.ReadDword(hive, subKey, valueName);
        return new RegistrySnapshotEntry(hive.ToString(), subKey, valueName, "DWord",
            current, null, current.HasValue);
    }

    public static RegistrySnapshotEntry CaptureString(
        IRegistryReader reader, RegistryHive hive, string subKey, string valueName)
    {
        var current = reader.ReadString(hive, subKey, valueName);
        return new RegistrySnapshotEntry(hive.ToString(), subKey, valueName, "String",
            null, current, current is not null);
    }

    public static void Restore(IRegistryWriter writer, RegistrySnapshotEntry entry)
    {
        var hive = Enum.Parse<RegistryHive>(entry.Hive);
        if (!entry.Existed)
        {
            writer.DeleteValue(hive, entry.SubKey, entry.ValueName);
            return;
        }
        switch (entry.Kind)
        {
            case "DWord" when entry.DwordValue.HasValue:
                writer.WriteDword(hive, entry.SubKey, entry.ValueName, entry.DwordValue.Value);
                break;
            case "String" when entry.StringValue is not null:
                writer.WriteString(hive, entry.SubKey, entry.ValueName, entry.StringValue);
                break;
            default:
                writer.DeleteValue(hive, entry.SubKey, entry.ValueName);
                break;
        }
    }
}
