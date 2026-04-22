using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Infrastructure.Drivers;

/// <summary>
/// Baixa e instala um update de driver via COM API da Windows Update Agent.
/// Requer privilégios de Administrador — caso contrário, retorna falha com
/// a mensagem de erro do sistema.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsUpdateDriverInstaller : IDriverInstaller
{
    public Task<DriverInstallResult> InstallAsync(AvailableDriverUpdate update, CancellationToken ct = default)
        => Task.Run(() => InstallCore(update, ct), ct);

    private static DriverInstallResult InstallCore(AvailableDriverUpdate update, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        try
        {
            var sessionType = Type.GetTypeFromProgID("Microsoft.Update.Session")
                ?? throw new InvalidOperationException("Microsoft.Update.Session indisponível.");
            var collType = Type.GetTypeFromProgID("Microsoft.Update.UpdateColl")
                ?? throw new InvalidOperationException("Microsoft.Update.UpdateColl indisponível.");

            dynamic session = Activator.CreateInstance(sessionType)!;
            dynamic searcher = session.CreateUpdateSearcher();

            // Busca o update específico pela Identity.UpdateID
            var criteria = $"UpdateID='{update.UpdateId}' and IsInstalled=0";
            dynamic searchResult = searcher.Search(criteria);
            dynamic found = searchResult.Updates;
            if (found.Count == 0)
            {
                return new DriverInstallResult(false, update.UpdateId, false,
                    "Update não encontrado na fonte (pode já estar instalado).");
            }

            dynamic toInstall = Activator.CreateInstance(collType)!;
            for (int i = 0; i < found.Count; i++)
            {
                toInstall.Add(found[i]);
            }

            // Aceita EULA se preciso
            for (int i = 0; i < toInstall.Count; i++)
            {
                try
                {
                    if (!toInstall[i].EulaAccepted)
                    {
                        toInstall[i].AcceptEula();
                    }
                }
#pragma warning disable CA1031
                catch { /* driver updates raramente têm EULA */ }
#pragma warning restore CA1031
            }

            // Download
            dynamic downloader = session.CreateUpdateDownloader();
            downloader.Updates = toInstall;
            dynamic dlRes = downloader.Download();
            int dlCode = (int)dlRes.ResultCode;
            if (dlCode != 2 /* orcSucceeded */ && dlCode != 3 /* SucceededWithErrors */)
            {
                return new DriverInstallResult(false, update.UpdateId, false,
                    $"Download falhou (ResultCode={dlCode}).");
            }

            // Install
            dynamic installer = session.CreateUpdateInstaller();
            installer.Updates = toInstall;
            dynamic insRes = installer.Install();
            int insCode = (int)insRes.ResultCode;
            bool reboot = (bool)insRes.RebootRequired;

            if (insCode == 2 || insCode == 3)
            {
                return new DriverInstallResult(true, update.UpdateId, reboot, null);
            }

            return new DriverInstallResult(false, update.UpdateId, reboot,
                $"Instalação falhou (ResultCode={insCode}).");
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return new DriverInstallResult(false, update.UpdateId, false, ex.Message);
        }
    }
}
