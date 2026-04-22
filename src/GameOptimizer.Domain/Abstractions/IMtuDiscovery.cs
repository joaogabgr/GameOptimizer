using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Domain.Abstractions;

public interface IMtuDiscovery
{
    /// <summary>
    /// Descobre a MTU ótima para cada interface física ativa via ICMP com flag
    /// <c>Don't Fragment</c> + busca binária.
    /// </summary>
    Task<IReadOnlyList<MtuInfo>> DiscoverAsync(CancellationToken ct = default);
}
