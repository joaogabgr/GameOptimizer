using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using GameOptimizer.Presentation.Wpf.ViewModels;

namespace GameOptimizer.Presentation.Wpf.Views;

[SupportedOSPlatform("windows")]
public partial class DriversView : UserControl
{
    public DriversView() => InitializeComponent();

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is DriversViewModel vm && vm.Items.Count == 0)
        {
            await vm.ScanCommand.ExecuteAsync(null);
        }
    }
}
