using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using GameOptimizer.Presentation.Wpf.ViewModels;

namespace GameOptimizer.Presentation.Wpf.Views;

[SupportedOSPlatform("windows")]
public partial class GamesView : UserControl
{
    public GamesView() => InitializeComponent();

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is GamesViewModel vm && vm.Items.Count == 0)
        {
            await vm.ScanCommand.ExecuteAsync(null);
        }
    }
}
