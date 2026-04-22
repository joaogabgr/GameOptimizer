using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Application.AntiCheat;

public sealed record CheckAntiCheatStatusQuery : IQuery<IReadOnlyList<AntiCheatDetection>>;

public sealed class CheckAntiCheatStatusQueryHandler
    : IQueryHandler<CheckAntiCheatStatusQuery, IReadOnlyList<AntiCheatDetection>>
{
    private readonly IAntiCheatDetailedDetector _detector;
    private readonly ILogger<CheckAntiCheatStatusQueryHandler> _logger;

    public CheckAntiCheatStatusQueryHandler(
        IAntiCheatDetailedDetector detector,
        ILogger<CheckAntiCheatStatusQueryHandler> logger)
    {
        _detector = detector;
        _logger = logger;
    }

    public async Task<IReadOnlyList<AntiCheatDetection>> HandleAsync(CheckAntiCheatStatusQuery query, CancellationToken ct = default)
    {
        var result = await _detector.DetectDetailedAsync(ct).ConfigureAwait(false);
        _logger.LogInformation("Status anticheat: {Count} detecções", result.Count);
        return result;
    }
}
