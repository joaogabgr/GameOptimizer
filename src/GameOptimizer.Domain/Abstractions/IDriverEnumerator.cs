using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Domain.Abstractions;

public interface IDriverEnumerator
{
    /// <summary>Enumera todos os drivers PnP assinados instalados no sistema.</summary>
    Task<IReadOnlyList<InstalledDriver>> EnumerateAsync(CancellationToken ct = default);
}
