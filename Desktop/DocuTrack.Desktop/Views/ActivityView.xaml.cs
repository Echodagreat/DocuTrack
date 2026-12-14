using System.Windows;
using System.Windows.Controls;
using DocuTrack.Desktop.ViewModels;

namespace DocuTrack.Desktop.Views;

public partial class ActivityView : UserControl
{
    private bool _loaded;

    public ActivityView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded || DataContext is not ActivityViewModel viewModel)
        {
            return;
        }

        _loaded = true;
        await viewModel.LoadAsync();
    }
}
