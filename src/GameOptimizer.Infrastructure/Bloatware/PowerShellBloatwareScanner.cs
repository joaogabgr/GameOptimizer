using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Common;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Infrastructure.Bloatware;

/// <summary>
/// Scanner de bloatware via subprocess <c>powershell.exe</c>. Usa
/// <c>Get-AppxPackage -AllUsers</c> para pacotes instalados e
/// <c>Get-AppxProvisionedPackage -Online</c> para imagens provisionadas.
///
/// <para>Remoção faz sempre as duas etapas (pacote + provisioning) pra evitar
/// re-instalação silenciosa em Feature Updates.</para>
///
/// <para>Remoção restrita à whitelist embedded — não aceita pacote arbitrário.</para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class PowerShellBloatwareScanner : IBloatwareScanner
{
    private readonly IProcessRunner _runner;
    private readonly BloatwarePackageCatalog _catalog;
    private readonly ILogger<PowerShellBloatwareScanner> _logger;

    public PowerShellBloatwareScanner(IProcessRunner runner, ILogger<PowerShellBloatwareScanner> logger)
    {
        _runner = runner;
        _catalog = new BloatwarePackageCatalog();
        _logger = logger;
    }

    public async Task<IReadOnlyList<BloatwarePackage>> ScanAsync(CancellationToken ct = default)
    {
        var installed = await GetInstalledPackageNamesAsync(ct).ConfigureAwait(false);
        var provisioned = await GetProvisionedPackageNamesAsync(ct).ConfigureAwait(false);

        var results = new List<BloatwarePackage>(_catalog.Entries.Count);
        foreach (var entry in _catalog.Entries)
        {
            var isInstalled = installed.Any(p => p.Contains(entry.Pattern, StringComparison.OrdinalIgnoreCase));
            var isProvisioned = provisioned.Any(p => p.Contains(entry.Pattern, StringComparison.OrdinalIgnoreCase));
            results.Add(new BloatwarePackage(
                Id: entry.Id,
                Pattern: entry.Pattern,
                DisplayName: entry.DisplayName,
                Category: entry.Category,
                IsInstalled: isInstalled,
                IsProvisioned: isProvisioned));
        }
        return results;
    }

    public async Task<bool> RemoveAsync(string packageId, CancellationToken ct = default)
    {
        var entry = _catalog.FindById(packageId);
        if (entry is null)
        {
            _logger.LogWarning("Pacote {Id} não está no catálogo whitelist — remoção negada", packageId);
            return false;
        }

        var pattern = entry.Pattern;
        var script =
            "Get-AppxPackage -AllUsers | Where-Object { $_.Name -like '" + pattern + "*' } | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue; " +
            "Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -like '" + pattern + "*' } | Remove-AppxProvisionedPackage -Online -AllUsers -ErrorAction SilentlyContinue";

        var result = await _runner
            .RunAsync("powershell.exe",
                new[] { "-NoProfile", "-NonInteractive", "-Command", script }, ct)
            .ConfigureAwait(false);

        if (result.Success)
        {
            _logger.LogInformation("Bloatware {Id} ({Pattern}) removido", entry.Id, pattern);
        }
        else
        {
            _logger.LogWarning("Falha ao remover {Id}: {Err}", entry.Id, result.StdErr);
        }
        return result.Success;
    }

    private async Task<IReadOnlyList<string>> GetInstalledPackageNamesAsync(CancellationToken ct)
    {
        // -AllUsers exige admin. Sem admin, lista do perfil atual — suficiente para
        // identificar o que ESTÁ instalado pro usuário. Remoção posterior eleva.
        const string cmd = "Get-AppxPackage | Select-Object -ExpandProperty Name";
        var result = await _runner
            .RunAsync("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-Command", cmd }, ct)
            .ConfigureAwait(false);
        return ParseLines(result.StdOut);
    }

    private async Task<IReadOnlyList<string>> GetProvisionedPackageNamesAsync(CancellationToken ct)
    {
        const string cmd = "Get-AppxProvisionedPackage -Online | Select-Object -ExpandProperty DisplayName";
        var result = await _runner
            .RunAsync("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-Command", cmd }, ct)
            .ConfigureAwait(false);
        return ParseLines(result.StdOut);
    }

    private static IReadOnlyList<string> ParseLines(string output) =>
        output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
              .Where(l => l.Length > 0)
              .ToList();
}
