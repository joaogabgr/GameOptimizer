using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Application.Games;

public sealed class DetectGamesQueryHandler : IQueryHandler<DetectGamesQuery, IReadOnlyList<DetectedGameEntry>>
{
    private readonly IEnumerable<IGameProfile> _profiles;
    private readonly ILogger<DetectGamesQueryHandler> _logger;

    public DetectGamesQueryHandler(IEnumerable<IGameProfile> profiles, ILogger<DetectGamesQueryHandler> logger)
    {
        _profiles = profiles;
        _logger = logger;
    }

    public async Task<IReadOnlyList<DetectedGameEntry>> HandleAsync(DetectGamesQuery query, CancellationToken ct = default)
    {
        var results = new List<DetectedGameEntry>();
        foreach (var profile in _profiles)
        {
            try
            {
                var detected = await profile.DetectAsync(ct).ConfigureAwait(false);
                if (detected is not null)
                {
                    results.Add(new DetectedGameEntry(profile.Id, detected, profile.IsReadOnlyProfile));
                }
            }
#pragma warning disable CA1031
            catch (Exception ex)
#pragma warning restore CA1031
            {
                _logger.LogWarning(ex, "Detecção falhou para {ProfileId}", profile.Id);
            }
        }
        return results;
    }
}
