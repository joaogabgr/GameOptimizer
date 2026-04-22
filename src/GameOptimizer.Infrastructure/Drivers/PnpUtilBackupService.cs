using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Infrastructure.Drivers;

/// <summary>
/// Backup de drivers de terceiros via <c>pnputil /export-driver * &lt;pasta&gt;</c>.
/// Gera uma subpasta timestampada (ex. 2026-04-22_1530) contendo um diretório
/// por driver exportado, com o INF e arquivos associados — exatamente o formato
/// que o próprio pnputil aceita para reimportação.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PnpUtilBackupService : IDriverBackupService
{
    private readonly IProcessRunner _runner;

    public PnpUtilBackupService(IProcessRunner runner) => _runner = runner;

    public async Task<DriverBackupResult> BackupAllAsync(string destinationRoot, CancellationToken ct = default)
    {
        try
        {
            var stamp = DateTimeOffset.Now.ToString("yyyy-MM-dd_HHmm", System.Globalization.CultureInfo.InvariantCulture);
            var dir = Path.Combine(destinationRoot, stamp);
            Directory.CreateDirectory(dir);

            var result = await _runner.RunAsync(
                "pnputil.exe",
                new[] { "/export-driver", "*", dir },
                ct).ConfigureAwait(false);

            if (!result.Success)
            {
                return new DriverBackupResult(false, dir, 0,
                    $"pnputil saiu com código {result.ExitCode}: {result.StdErr.Trim()}");
            }

            var count = Directory.Exists(dir)
                ? Directory.GetDirectories(dir).Length
                : 0;

            return new DriverBackupResult(true, dir, count, null);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return new DriverBackupResult(false, destinationRoot, 0, ex.Message);
        }
    }
}
