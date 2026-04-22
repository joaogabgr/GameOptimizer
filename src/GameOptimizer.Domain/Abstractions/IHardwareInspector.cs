using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Domain.Abstractions;

public interface IHardwareInspector
{
    Task<HardwareProfile> GetProfileAsync(CancellationToken ct = default);
}
