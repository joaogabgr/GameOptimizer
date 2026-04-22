using System.Management;
using System.Runtime.Versioning;

namespace GameOptimizer.Infrastructure.AntiCheat;

public interface ISystemDriverEnumerator
{
    /// <summary>Retorna nomes de drivers kernel em execução (State='Running').</summary>
    Task<IReadOnlySet<string>> GetRunningDriverNamesAsync(CancellationToken ct = default);
}

/// <summary>
/// Enumera drivers kernel via <c>SELECT Name FROM Win32_SystemDriver WHERE State='Running'</c>.
/// Resultado é case-insensitive.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WmiSystemDriverEnumerator : ISystemDriverEnumerator
{
    public Task<IReadOnlySet<string>> GetRunningDriverNamesAsync(CancellationToken ct = default)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var searcher = new ManagementObjectSearcher(
            "SELECT Name FROM Win32_SystemDriver WHERE State='Running'");
        foreach (var obj in searcher.Get())
        {
            ct.ThrowIfCancellationRequested();
            var name = obj["Name"] as string;
            if (!string.IsNullOrEmpty(name))
            {
                names.Add(name);
            }
        }
        return Task.FromResult<IReadOnlySet<string>>(names);
    }
}
