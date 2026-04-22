using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using GameOptimizer.Presentation.Wpf.ViewModels;

namespace GameOptimizer.Presentation.Wpf.Views;

[SupportedOSPlatform("windows")]
public partial class HistoryView : UserControl
{
    public HistoryView() => InitializeComponent();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is HistoryViewModel vm)
        {
            vm.LoadCommand.Execute(null);
        }
    }
}
