using System.Collections.Concurrent;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Wrapper cacheado (TTL 5s) sobre <c>netsh int tcp show global</c> — os 3
/// detectores TCP consomem o mesmo output sem invocar o processo 3x.
/// </summary>
public interface INetshTcpGlobalProbe
{
    /// <summary>
    /// Retorna o valor da configuração identificada por <paramref name="headerPrefix"/>
    /// (ex: <c>"Receive Segment Coalescing State"</c>) ou null se não encontrada.
    /// </summary>
    Task<string?> GetValueAsync(string headerPrefix, CancellationToken ct = default);
}

public sealed class NetshTcpGlobalProbe : INetshTcpGlobalProbe
{
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(5);

    private readonly IProcessRunner _runner;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ConcurrentDictionary<string, string> _parsed = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset _loadedAt = DateTimeOffset.MinValue;

    public NetshTcpGlobalProbe(IProcessRunner runner) => _runner = runner;

    public async Task<string?> GetValueAsync(string headerPrefix, CancellationToken ct = default)
    {
        await EnsureFreshAsync(ct).ConfigureAwait(false);
        return _parsed.TryGetValue(headerPrefix, out var v) ? v : null;
    }

    private async Task EnsureFreshAsync(CancellationToken ct)
    {
        if (DateTimeOffset.UtcNow - _loadedAt < Ttl)
        {
            return;
        }
        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (DateTimeOffset.UtcNow - _loadedAt < Ttl)
            {
                return;
            }
            var result = await _runner.RunAsync("netsh",
                new[] { "int", "tcp", "show", "global" }, ct).ConfigureAwait(false);
            _parsed.Clear();
            if (result.Success)
            {
                foreach (var (header, value) in ParseOutput(result.StdOut))
                {
                    _parsed[header] = value;
                }
            }
            _loadedAt = DateTimeOffset.UtcNow;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Formato esperado:
    /// <code>Receive Segment Coalescing State   : disabled</code>
    /// </summary>
    internal static IEnumerable<(string Header, string Value)> ParseOutput(string output)
    {
        foreach (var raw in output.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var idx = line.IndexOf(':');
            if (idx <= 0 || idx == line.Length - 1)
            {
                continue;
            }
            var header = line[..idx].Trim();
            var value = line[(idx + 1)..].Trim();
            if (header.Length == 0 || value.Length == 0)
            {
                continue;
            }
            yield return (header, value);
        }
    }
}
