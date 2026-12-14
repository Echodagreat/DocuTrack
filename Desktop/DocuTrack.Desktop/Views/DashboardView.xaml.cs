using System.Windows.Controls;
using DocuTrack.Desktop.ViewModels;

namespace DocuTrack.Desktop.Views;

public partial class DashboardView : UserControl
{
    private bool _loaded;

    public DashboardView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_loaded || DataContext is not DashboardViewModel viewModel)
        {
            return;
        }

        _loaded = true;
        await viewModel.LoadAsync();
    }
}
