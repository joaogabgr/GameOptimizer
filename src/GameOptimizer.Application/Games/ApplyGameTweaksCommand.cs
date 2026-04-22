using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Application.Games;

public sealed record ApplyGameTweaksCommand(string ProfileId) : ICommand<ApplyGameTweaksResult>;

public sealed record ApplyGameTweaksResult(bool Success, string? ProfileId, string? ErrorMessage);

public sealed class ApplyGameTweaksCommandHandler : ICommandHandler<ApplyGameTweaksCommand, ApplyGameTweaksResult>
{
    private readonly IEnumerable<IGameProfile> _profiles;
    private readonly IRuleExecutionRepository _executions;
    private readonly ILogger<ApplyGameTweaksCommandHandler> _logger;

    public ApplyGameTweaksCommandHandler(
        IEnumerable<IGameProfile> profiles,
        IRuleExecutionRepository executions,
        ILogger<ApplyGameTweaksCommandHandler> logger)
    {
        _profiles = profiles;
        _executions = executions;
        _logger = logger;
    }

    public async Task<ApplyGameTweaksResult> HandleAsync(ApplyGameTweaksCommand command, CancellationToken ct = default)
    {
        var profile = _profiles.FirstOrDefault(p => string.Equals(p.Id, command.ProfileId, StringComparison.OrdinalIgnoreCase));
        if (profile is null)
        {
            return new ApplyGameTweaksResult(false, command.ProfileId, "Profile não existe.");
        }
        if (profile.IsReadOnlyProfile)
        {
            return new ApplyGameTweaksResult(false, profile.Id, "Profile read-only. Aplicação automática bloqueada por anticheat.");
        }

        var detected = await profile.DetectAsync(ct).ConfigureAwait(false);
        if (detected is null)
        {
            return new ApplyGameTweaksResult(false, profile.Id, "Jogo não detectado.");
        }

        try
        {
            var snapshot = await profile.CaptureSnapshotAsync(detected, ct).ConfigureAwait(false);
            await profile.ApplyAsync(detected, ct).ConfigureAwait(false);
            await _executions.AddAsync(
                RuleExecution.Successful($"game:{profile.Id}", snapshot, null),
                ct).ConfigureAwait(false);
            _logger.LogInformation("Tweaks aplicados em {ProfileId}", profile.Id);
            return new ApplyGameTweaksResult(true, profile.Id, null);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _logger.LogError(ex, "Falha ao aplicar tweaks de {ProfileId}", profile.Id);
            await _executions.AddAsync(
                RuleExecution.Failed($"game:{profile.Id}", ex.Message), ct).ConfigureAwait(false);
            return new ApplyGameTweaksResult(false, profile.Id, ex.Message);
        }
    }
}
