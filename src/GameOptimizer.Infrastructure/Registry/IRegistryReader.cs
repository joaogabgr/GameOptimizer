namespace GameOptimizer.Infrastructure.Registry;

/// <summary>
/// Wrapper sobre <see cref="Microsoft.Win32.Registry"/> para facilitar testes
/// (implementações podem ser mockadas).
/// </summary>
public interface IRegistryReader
{
    /// <summary>Retorna DWORD em <paramref name="valueName"/> ou null se ausente.</summary>
    int? ReadDword(RegistryHive hive, string subKey, string valueName);

    string? ReadString(RegistryHive hive, string subKey, string valueName);

    /// <summary>Enumera subchaves imediatas de <paramref name="subKey"/>.</summary>
    IReadOnlyList<string> GetSubKeyNames(RegistryHive hive, string subKey);

    /// <summary>Enumera nomes de valores de uma chave.</summary>
    IReadOnlyList<string> GetValueNames(RegistryHive hive, string subKey);

    /// <summary>True se a chave existe.</summary>
    bool KeyExists(RegistryHive hive, string subKey);
}

/// <summary>
/// Wrapper de escrita. Separado de leitura (ISP).
/// </summary>
public interface IRegistryWriter
{
    void WriteDword(RegistryHive hive, string subKey, string valueName, int value);

    void WriteString(RegistryHive hive, string subKey, string valueName, string value);

    void DeleteValue(RegistryHive hive, string subKey, string valueName);
}

public enum RegistryHive
{
    LocalMachine,
    CurrentUser,
    Users,
    ClassesRoot,
}
