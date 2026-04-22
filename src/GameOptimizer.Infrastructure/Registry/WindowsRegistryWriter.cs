using System.Runtime.Versioning;
using Win32 = Microsoft.Win32;

namespace GameOptimizer.Infrastructure.Registry;

[SupportedOSPlatform("windows")]
public sealed class WindowsRegistryWriter : IRegistryWriter
{
    public void WriteDword(RegistryHive hive, string subKey, string valueName, int value)
    {
        using var key = OpenOrCreate(hive, subKey);
        key.SetValue(valueName, value, Win32.RegistryValueKind.DWord);
    }

    public void WriteString(RegistryHive hive, string subKey, string valueName, string value)
    {
        using var key = OpenOrCreate(hive, subKey);
        key.SetValue(valueName, value, Win32.RegistryValueKind.String);
    }

    public void DeleteValue(RegistryHive hive, string subKey, string valueName)
    {
        using var key = OpenForWrite(hive, subKey);
        key?.DeleteValue(valueName, throwOnMissingValue: false);
    }

    private static Win32.RegistryKey OpenOrCreate(RegistryHive hive, string subKey)
    {
        var root = Root(hive);
        return root.CreateSubKey(subKey, writable: true)
            ?? throw new InvalidOperationException($"Não foi possível criar {subKey}");
    }

    private static Win32.RegistryKey? OpenForWrite(RegistryHive hive, string subKey)
        => Root(hive).OpenSubKey(subKey, writable: true);

    private static Win32.RegistryKey Root(RegistryHive hive) => hive switch
    {
        RegistryHive.LocalMachine => Win32.Registry.LocalMachine,
        RegistryHive.CurrentUser => Win32.Registry.CurrentUser,
        RegistryHive.Users => Win32.Registry.Users,
        RegistryHive.ClassesRoot => Win32.Registry.ClassesRoot,
        _ => throw new ArgumentOutOfRangeException(nameof(hive)),
    };
}
