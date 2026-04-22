using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.Versioning;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameOptimizer.Application.Abstractions;
using GameOptimizer.Application.Drivers;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Presentation.Wpf.Services;

namespace GameOptimizer.Presentation.Wpf.ViewModels;

[SupportedOSPlatform("windows")]
public sealed partial class DriversViewModel : ObservableObject
{
    private readonly IQueryHandler<ScanDriversQuery, IReadOnlyList<InstalledDriver>> _scan;
    private readonly IQueryHandler<CheckDriverUpdatesQuery, DriverUpdateReport> _check;
    private readonly ICommandHandler<BackupAllDriversCommand, DriverBackupResult> _backup;
    private readonly ICommandHandler<InstallAllOutdatedCommand, InstallAllOutdatedResult> _installAll;
    private readonly IDialogService _dialogs;

    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private int _signedCount;
    [ObservableProperty] private int _unsignedCount;
    [ObservableProperty] private int _outdatedCount;

    public ObservableCollection<DriverRow> Items { get; } = new();

    public ICollectionView ItemsView { get; }

    public DriversViewModel(
        IQueryHandler<ScanDriversQuery, IReadOnlyList<InstalledDriver>> scan,
        IQueryHandler<CheckDriverUpdatesQuery, DriverUpdateReport> check,
        ICommandHandler<BackupAllDriversCommand, DriverBackupResult> backup,
        ICommandHandler<InstallAllOutdatedCommand, InstallAllOutdatedResult> installAll,
        IDialogService dialogs)
    {
        _scan = scan;
        _check = check;
        _backup = backup;
        _installAll = installAll;
        _dialogs = dialogs;

        ItemsView = CollectionViewSource.GetDefaultView(Items);
        ItemsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(DriverRow.CategoryLabel)));
        ItemsView.SortDescriptions.Add(new SortDescription(
            nameof(DriverRow.CategoryLabel), ListSortDirection.Ascending));
        ItemsView.SortDescriptions.Add(new SortDescription(
            nameof(DriverRow.DeviceName), ListSortDirection.Ascending));
    }

    [RelayCommand]
    private async Task ScanAsync()
    {
        IsBusy = true;
        try
        {
            Items.Clear();
            OutdatedCount = 0;
            StatusMessage = "Enumerando drivers...";
            var drivers = await _scan.HandleAsync(new ScanDriversQuery());
            foreach (var d in drivers)
            {
                Items.Add(new DriverRow(d));
            }
            TotalCount = drivers.Count;
            SignedCount = drivers.Count(d => d.IsSigned);
            UnsignedCount = TotalCount - SignedCount;
            StatusMessage = $"{TotalCount} drivers · {SignedCount} assinados · {UnsignedCount} não assinados";
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            StatusMessage = $"❌ Falha ao enumerar: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CheckUpdatesAsync()
    {
        IsBusy = true;
        StatusMessage = "Consultando Windows Update (pode levar alguns segundos)...";
        try
        {
            var report = await _check.HandleAsync(new CheckDriverUpdatesQuery());

            var byDeviceId = report.Rows.ToDictionary(r => r.Installed.DeviceId, r => r);
            foreach (var row in Items)
            {
                if (byDeviceId.TryGetValue(row.DeviceId, out var corr))
                {
                    row.ApplyCorrelation(corr);
                }
            }
            OutdatedCount = report.Rows.Count(r => r.State == DriverUpdateState.Outdated);

            var errorText = report.SourceErrors.Count > 0
                ? $" · {report.SourceErrors.Count} fonte(s) falharam"
                : string.Empty;

            StatusMessage = OutdatedCount == 0
                ? $"✅ Todos os drivers estão atualizados conforme o Windows Update.{errorText}"
                : $"{OutdatedCount} driver(s) desatualizado(s) encontrado(s).{errorText}";

            if (report.SourceErrors.Count > 0)
            {
                _dialogs.Info("Avisos da consulta",
                    string.Join("\n", report.SourceErrors));
            }
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            StatusMessage = $"❌ Falha ao consultar updates: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task UpdateAllAsync()
    {
        if (!AdminChecker.IsRunningAsAdmin())
        {
            _dialogs.Error("Administrador necessário",
                "Instalar drivers via Windows Update exige privilégios de Administrador.");
            return;
        }

        var toInstall = Items
            .Where(i => i.HasUpdate && i.Update is not null)
            .Select(i => i.Update!)
            .ToList();

        if (toInstall.Count == 0)
        {
            _dialogs.Info("Nada a atualizar", "Não há drivers desatualizados detectados.");
            return;
        }

        if (!_dialogs.Confirm($"Atualizar {toInstall.Count} driver(s)?",
            "Um ponto de restauração do sistema será criado antes de iniciar.\n" +
            "Os drivers serão baixados e instalados via Windows Update.\n\n" +
            "Pode ser necessário reiniciar o sistema após a conclusão."))
        {
            return;
        }

        IsBusy = true;
        StatusMessage = "Criando ponto de restauração + instalando drivers...";
        try
        {
            var result = await _installAll.HandleAsync(
                new InstallAllOutdatedCommand(toInstall, CreateRestorePoint: true));

            var lines = new List<string>
            {
                result.RestorePointCreated
                    ? "✅ Ponto de restauração criado."
                    : "⚠ Ponto de restauração não foi criado.",
                $"✅ Sucesso: {result.Succeeded}/{result.Total}",
            };
            if (result.Failed > 0)
            {
                lines.Add($"❌ Falhas: {result.Failed}");
                foreach (var f in result.Results.Where(r => !r.Success).Take(10))
                {
                    lines.Add($"  · {f.UpdateId}: {f.ErrorMessage}");
                }
            }
            if (result.RebootRequired)
            {
                lines.Add("🔄 Reinicialização necessária.");
            }

            StatusMessage = $"Concluído: {result.Succeeded}/{result.Total} instalados"
                            + (result.RebootRequired ? " · reboot necessário" : string.Empty);
            _dialogs.Info("Atualização concluída", string.Join("\n", lines));

            // Re-scan para refletir novas versões
            await ScanAsync();
            await CheckUpdatesAsync();
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            StatusMessage = $"❌ Falha: {ex.Message}";
            _dialogs.Error("Falha ao atualizar", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task BackupAllAsync()
    {
        if (!_dialogs.Confirm("Backup de drivers",
            "Vou exportar TODOS os drivers de terceiros para uma pasta timestampada em\n" +
            "%LocalAppData%\\GameOptimizer\\DriverBackups\\.\n\n" +
            "Isso pode levar alguns minutos e ocupar algumas centenas de MB. Continuar?"))
        {
            return;
        }

        IsBusy = true;
        StatusMessage = "Exportando drivers via pnputil...";
        try
        {
            var root = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GameOptimizer", "DriverBackups");

            var result = await _backup.HandleAsync(new BackupAllDriversCommand(root));
            if (result.Success)
            {
                StatusMessage = $"✅ {result.DriverCount} drivers exportados para {result.BackupPath}";
                _dialogs.Info("Backup concluído",
                    $"{result.DriverCount} drivers exportados em:\n{result.BackupPath}");
            }
            else
            {
                StatusMessage = $"❌ {result.ErrorMessage}";
                _dialogs.Error("Backup falhou", result.ErrorMessage ?? "Erro desconhecido.");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed partial class DriverRow : ObservableObject
{
    public string DeviceId { get; }
    public string DeviceName { get; }
    public DriverCategory Category { get; }
    public string CategoryLabel { get; }
    public string? Provider { get; }
    public string? Version { get; }
    public string? DateText { get; }
    public string? HardwareId { get; }
    public string SignedText { get; }

    [ObservableProperty] private string? _availableVersion;
    [ObservableProperty] private string _stateLabel = "—";
    [ObservableProperty] private bool _hasUpdate;

    public AvailableDriverUpdate? Update { get; private set; }

    public DriverRow(InstalledDriver d)
    {
        DeviceId = d.DeviceId;
        DeviceName = d.DeviceName;
        Category = d.Category;
        CategoryLabel = FormatCategory(d.Category);
        Provider = d.Provider;
        Version = d.Version;
        DateText = d.DriverDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        HardwareId = d.HardwareId;
        SignedText = d.IsSigned ? "✓" : "✗";
    }

    public void ApplyCorrelation(DriverUpdateCorrelator.CorrelatedDriver corr)
    {
        Update = corr.Update;
        switch (corr.State)
        {
            case DriverUpdateState.Outdated:
                AvailableVersion = corr.Update?.NewVersion;
                StateLabel = "🔶 Desatualizado";
                HasUpdate = true;
                break;
            case DriverUpdateState.UpToDate:
                AvailableVersion = null;
                StateLabel = "✅ Atualizado";
                HasUpdate = false;
                break;
            default:
                AvailableVersion = null;
                StateLabel = "—";
                HasUpdate = false;
                break;
        }
    }

    private static string FormatCategory(DriverCategory c) => c switch
    {
        DriverCategory.Display => "🖥  Display",
        DriverCategory.Audio => "🔊 Áudio",
        DriverCategory.Network => "🌐 Rede",
        DriverCategory.Bluetooth => "📡 Bluetooth",
        DriverCategory.Chipset => "⚙ Chipset",
        DriverCategory.Storage => "💾 Armazenamento",
        DriverCategory.Usb => "🔌 USB",
        DriverCategory.Input => "⌨ Entrada",
        DriverCategory.Printer => "🖨 Impressora",
        DriverCategory.Imaging => "📷 Imagem",
        DriverCategory.System => "🧩 Sistema",
        _ => "❓ Outros",
    };
}
