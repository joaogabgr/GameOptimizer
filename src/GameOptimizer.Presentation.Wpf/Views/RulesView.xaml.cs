using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using GameOptimizer.Presentation.Wpf.ViewModels;

namespace GameOptimizer.Presentation.Wpf.Views;

[SupportedOSPlatform("windows")]
public partial class RulesView : UserControl
{
    public RulesView() => InitializeComponent();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is RulesViewModel vm && vm.Rules.Count == 0)
        {
            vm.LoadCommand.Execute(null);
        }
    }
}
