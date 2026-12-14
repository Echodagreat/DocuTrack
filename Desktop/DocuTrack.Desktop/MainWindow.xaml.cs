using System.Windows;
using DocuTrack.Desktop.ViewModels;
using DocuTrack.Desktop.Views;

namespace DocuTrack.Desktop;

public partial class MainWindow : Window
{
    private MainViewModel? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel || ReferenceEquals(_viewModel, viewModel))
        {
            return;
        }

        _viewModel = viewModel;
        _viewModel.ChangePasswordRequested += OpenChangePasswordDialog;
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.ChangePasswordRequested -= OpenChangePasswordDialog;
        }
    }

    private void OpenChangePasswordDialog()
    {
        var dialog = new ChangePasswordWindow(App.Api)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            MessageBox.Show(
                "Your password was changed. Please sign in again with the new password.",
                "Password changed",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            _viewModel?.EndSessionLocally();
        }
    }
}
