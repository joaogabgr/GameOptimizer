using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Domain.Abstractions;

public interface IAntiCheatDetector
{
    Task<IReadOnlyCollection<AntiCheatType>> DetectRunningAsync(CancellationToken ct = default);
}
