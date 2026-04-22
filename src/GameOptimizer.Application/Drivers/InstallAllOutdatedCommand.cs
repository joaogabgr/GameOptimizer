using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Application.Drivers;

public sealed record InstallAllOutdatedCommand(
    IReadOnlyList<AvailableDriverUpdate> Updates,
    bool CreateRestorePoint) : ICommand<InstallAllOutdatedResult>;

public sealed record InstallAllOutdatedResult(
    int Total,
    int Succeeded,
    int Failed,
    bool RestorePointCreated,
    bool RebootRequired,
    IReadOnlyList<DriverInstallResult> Results);

public sealed class InstallAllOutdatedCommandHandler
    : ICommandHandler<InstallAllOutdatedCommand, InstallAllOutdatedResult>
{
    private readonly IDriverInstaller _installer;
    private readonly ISystemRestoreService _restore;

    public InstallAllOutdatedCommandHandler(IDriverInstaller installer, ISystemRestoreService restore)
    {
        _installer = installer;
        _restore = restore;
    }

    public async Task<InstallAllOutdatedResult> HandleAsync(InstallAllOutdatedCommand command, CancellationToken ct = default)
    {
        var restoreCreated = false;
        if (command.CreateRestorePoint)
        {
            try
            {
                await _restore.CreateRestorePointAsync(
                    "GameOptimizer: antes de atualizar drivers", ct).ConfigureAwait(false);
                restoreCreated = true;
            }
#pragma warning disable CA1031
            catch
#pragma warning restore CA1031
            {
                // restore point falha silenciosamente (pode estar desabilitado no drive do sistema)
            }
        }

        var results = new List<DriverInstallResult>();
        var succeeded = 0;
        var failed = 0;
        var reboot = false;
        foreach (var upd in command.Updates)
        {
            ct.ThrowIfCancellationRequested();
            var r = await _installer.InstallAsync(upd, ct).ConfigureAwait(false);
            results.Add(r);
            if (r.Success)
            {
                succeeded++;
                reboot = reboot || r.RebootRequired;
            }
            else
            {
                failed++;
            }
        }

        return new InstallAllOutdatedResult(
            command.Updates.Count, succeeded, failed, restoreCreated, reboot, results);
    }
}
