using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Application.Drivers;

public sealed record InstallDriverUpdateCommand(AvailableDriverUpdate Update) : ICommand<DriverInstallResult>;

public sealed class InstallDriverUpdateCommandHandler
    : ICommandHandler<InstallDriverUpdateCommand, DriverInstallResult>
{
    private readonly IDriverInstaller _installer;

    public InstallDriverUpdateCommandHandler(IDriverInstaller installer) => _installer = installer;

    public Task<DriverInstallResult> HandleAsync(InstallDriverUpdateCommand command, CancellationToken ct = default)
        => _installer.InstallAsync(command.Update, ct);
}
