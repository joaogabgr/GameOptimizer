namespace GameOptimizer.Domain.Abstractions;

public sealed record DriverBackupResult(bool Success, string BackupPath, int DriverCount, string? ErrorMessage);

public interface IDriverBackupService
{
    /// <summary>Exporta todos os drivers de terceiros para uma pasta timestampada (pnputil /export-driver *).</summary>
    Task<DriverBackupResult> BackupAllAsync(string destinationRoot, CancellationToken ct = default);
}
