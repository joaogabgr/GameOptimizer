using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using GameOptimizer.Presentation.Wpf.ViewModels;

namespace GameOptimizer.Presentation.Wpf.Views;

[SupportedOSPlatform("windows")]
public partial class BloatwareView : UserControl
{
    public BloatwareView() => InitializeComponent();

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is BloatwareViewModel vm && vm.Items.Count == 0)
        {
            await vm.LoadCommand.ExecuteAsync(null);
        }
    }
}
