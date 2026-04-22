using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;

namespace GameOptimizer.Application.Drivers;

public sealed record BackupAllDriversCommand(string DestinationRoot) : ICommand<DriverBackupResult>;

public sealed class BackupAllDriversCommandHandler : ICommandHandler<BackupAllDriversCommand, DriverBackupResult>
{
    private readonly IDriverBackupService _backup;

    public BackupAllDriversCommandHandler(IDriverBackupService backup) => _backup = backup;

    public Task<DriverBackupResult> HandleAsync(BackupAllDriversCommand command, CancellationToken ct = default)
        => _backup.BackupAllAsync(command.DestinationRoot, ct);
}
