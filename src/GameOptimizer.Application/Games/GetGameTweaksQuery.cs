using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Application.Games;

public sealed record GetGameTweaksQuery(string ProfileId) : IQuery<GameTweaksResult>;

public sealed record GameTweaksResult(
    bool Found,
    DetectedGame? Game,
    IReadOnlyList<GameTweak> Tweaks,
    bool IsReadOnly,
    string? Error);

public sealed class GetGameTweaksQueryHandler : IQueryHandler<GetGameTweaksQuery, GameTweaksResult>
{
    private readonly IEnumerable<IGameProfile> _profiles;
    private readonly ILogger<GetGameTweaksQueryHandler> _logger;

    public GetGameTweaksQueryHandler(IEnumerable<IGameProfile> profiles, ILogger<GetGameTweaksQueryHandler> logger)
    {
        _profiles = profiles;
        _logger = logger;
    }

    public async Task<GameTweaksResult> HandleAsync(GetGameTweaksQuery query, CancellationToken ct = default)
    {
        var profile = _profiles.FirstOrDefault(p => string.Equals(p.Id, query.ProfileId, StringComparison.OrdinalIgnoreCase));
        if (profile is null)
        {
            return new GameTweaksResult(false, null, Array.Empty<GameTweak>(), false, $"Profile '{query.ProfileId}' não existe.");
        }

        var detected = await profile.DetectAsync(ct).ConfigureAwait(false);
        if (detected is null)
        {
            return new GameTweaksResult(false, null, Array.Empty<GameTweak>(), profile.IsReadOnlyProfile, "Jogo não instalado.");
        }

        try
        {
            var tweaks = await profile.GetTweaksAsync(detected, ct).ConfigureAwait(false);
            return new GameTweaksResult(true, detected, tweaks, profile.IsReadOnlyProfile, null);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _logger.LogError(ex, "Falha ao obter tweaks de {ProfileId}", profile.Id);
            return new GameTweaksResult(true, detected, Array.Empty<GameTweak>(), profile.IsReadOnlyProfile, ex.Message);
        }
    }
}
