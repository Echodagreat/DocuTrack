using System.Windows.Controls;
using System.Windows.Input;
using DocuTrack.Desktop.ViewModels;

namespace DocuTrack.Desktop.Views;

public partial class DepartmentsView : UserControl
{
    private bool _loaded;

    public DepartmentsView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_loaded || DataContext is not DepartmentsViewModel viewModel)
        {
            return;
        }

        _loaded = true;
        await viewModel.LoadAsync();
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not DepartmentsViewModel viewModel)
        {
            return;
        }

        if (viewModel.RefreshCommand.CanExecute(null))
        {
            viewModel.RefreshCommand.Execute(null);
        }

        e.Handled = true;
    }
}
