using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Application.Games;

public sealed record RevertGameTweaksCommand(string ProfileId) : ICommand<ApplyGameTweaksResult>;

public sealed class RevertGameTweaksCommandHandler : ICommandHandler<RevertGameTweaksCommand, ApplyGameTweaksResult>
{
    private readonly IEnumerable<IGameProfile> _profiles;
    private readonly IRuleExecutionRepository _executions;
    private readonly ILogger<RevertGameTweaksCommandHandler> _logger;

    public RevertGameTweaksCommandHandler(
        IEnumerable<IGameProfile> profiles,
        IRuleExecutionRepository executions,
        ILogger<RevertGameTweaksCommandHandler> logger)
    {
        _profiles = profiles;
        _executions = executions;
        _logger = logger;
    }

    public async Task<ApplyGameTweaksResult> HandleAsync(RevertGameTweaksCommand command, CancellationToken ct = default)
    {
        var profile = _profiles.FirstOrDefault(p => string.Equals(p.Id, command.ProfileId, StringComparison.OrdinalIgnoreCase));
        if (profile is null)
        {
            return new ApplyGameTweaksResult(false, command.ProfileId, "Profile não existe.");
        }

        var detected = await profile.DetectAsync(ct).ConfigureAwait(false);
        if (detected is null)
        {
            return new ApplyGameTweaksResult(false, profile.Id, "Jogo não detectado.");
        }

        var last = await _executions
            .GetLastSuccessfulAsync($"game:{profile.Id}", ct)
            .ConfigureAwait(false);
        if (last is null)
        {
            return new ApplyGameTweaksResult(false, profile.Id, "Nenhum snapshot anterior — nada para reverter.");
        }

        try
        {
            await profile.RevertAsync(detected, last.PreviousStateJson ?? "{}", ct).ConfigureAwait(false);
            await _executions.AddAsync(
                new RuleExecution(
                    Guid.NewGuid(), $"game:{profile.Id}", DateTimeOffset.UtcNow,
                    true, wasRevert: true, null, null, null),
                ct).ConfigureAwait(false);
            _logger.LogInformation("Tweaks de {ProfileId} revertidos", profile.Id);
            return new ApplyGameTweaksResult(true, profile.Id, null);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _logger.LogError(ex, "Falha ao reverter {ProfileId}", profile.Id);
            return new ApplyGameTweaksResult(false, profile.Id, ex.Message);
        }
    }
}
