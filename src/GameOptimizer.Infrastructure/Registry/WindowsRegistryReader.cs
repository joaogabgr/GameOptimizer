using System.Runtime.Versioning;
using Win32 = Microsoft.Win32;

namespace GameOptimizer.Infrastructure.Registry;

/// <summary>
/// Implementação real sobre Microsoft.Win32.Registry.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsRegistryReader : IRegistryReader
{
    public int? ReadDword(RegistryHive hive, string subKey, string valueName)
    {
        using var key = OpenKey(hive, subKey, writable: false);
        if (key is null)
        {
            return null;
        }

        var value = key.GetValue(valueName);
        return value switch
        {
            int i => i,
            long l => (int)l,
            _ => null,
        };
    }

    public string? ReadString(RegistryHive hive, string subKey, string valueName)
    {
        using var key = OpenKey(hive, subKey, writable: false);
        return key?.GetValue(valueName) as string;
    }

    public IReadOnlyList<string> GetSubKeyNames(RegistryHive hive, string subKey)
    {
        using var key = OpenKey(hive, subKey, writable: false);
        return key?.GetSubKeyNames() ?? Array.Empty<string>();
    }

    public IReadOnlyList<string> GetValueNames(RegistryHive hive, string subKey)
    {
        using var key = OpenKey(hive, subKey, writable: false);
        return key?.GetValueNames() ?? Array.Empty<string>();
    }

    public bool KeyExists(RegistryHive hive, string subKey)
    {
        using var key = OpenKey(hive, subKey, writable: false);
        return key is not null;
    }

    private static Win32.RegistryKey? OpenKey(RegistryHive hive, string subKey, bool writable)
    {
        var root = hive switch
        {
            RegistryHive.LocalMachine => Win32.Registry.LocalMachine,
            RegistryHive.CurrentUser => Win32.Registry.CurrentUser,
            RegistryHive.Users => Win32.Registry.Users,
            RegistryHive.ClassesRoot => Win32.Registry.ClassesRoot,
            _ => throw new ArgumentOutOfRangeException(nameof(hive)),
        };
        return root.OpenSubKey(subKey, writable);
    }
}
