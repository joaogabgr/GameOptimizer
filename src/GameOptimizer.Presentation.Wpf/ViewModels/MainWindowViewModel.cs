using System.Diagnostics;
using System.Runtime.Versioning;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameOptimizer.Infrastructure.Common;

namespace GameOptimizer.Presentation.Wpf.ViewModels;

[SupportedOSPlatform("windows")]
public sealed partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isAdmin;

    public DiagnosticViewModel DiagnosticVm { get; }
    public RulesViewModel RulesVm { get; }
    public BloatwareViewModel BloatwareVm { get; }
    public DriversViewModel DriversVm { get; }
    public GamesViewModel GamesVm { get; }
    public HistoryViewModel HistoryVm { get; }

    public MainWindowViewModel(
        DiagnosticViewModel diag,
        RulesViewModel rules,
        BloatwareViewModel bloatware,
        DriversViewModel drivers,
        GamesViewModel games,
        HistoryViewModel history)
    {
        DiagnosticVm = diag;
        RulesVm = rules;
        BloatwareVm = bloatware;
        DriversVm = drivers;
        GamesVm = games;
        HistoryVm = history;
        IsAdmin = AdminChecker.IsRunningAsAdmin();
    }

    /// <summary>Relança o próprio executável solicitando elevação (UAC).</summary>
    [RelayCommand]
    private void RelaunchAsAdmin()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe))
        {
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = true,
                Verb = "runas",
            });
            System.Windows.Application.Current.Shutdown();
        }
#pragma warning disable CA1031
        catch
#pragma warning restore CA1031
        {
            // Usuário cancelou UAC — ignora.
        }
    }
}
