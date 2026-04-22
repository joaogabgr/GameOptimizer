using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using GameOptimizer.Presentation.Wpf.ViewModels;

namespace GameOptimizer.Presentation.Wpf.Views;

[SupportedOSPlatform("windows")]
public partial class DiagnosticView : UserControl
{
    public DiagnosticView() => InitializeComponent();

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is DiagnosticViewModel vm && vm.Findings.Count == 0)
        {
            await vm.RunCommand.ExecuteAsync(null);
        }
    }
}
