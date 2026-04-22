using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Domain.Abstractions;

public sealed record DriverInstallResult(
    bool Success,
    string UpdateId,
    bool RebootRequired,
    string? ErrorMessage);

public interface IDriverInstaller
{
    /// <summary>Baixa e instala um update previamente descoberto.</summary>
    Task<DriverInstallResult> InstallAsync(AvailableDriverUpdate update, CancellationToken ct = default);
}
