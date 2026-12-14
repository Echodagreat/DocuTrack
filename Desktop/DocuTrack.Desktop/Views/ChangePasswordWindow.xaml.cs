using System.Windows;
using DocuTrack.Desktop.Services;
using DocuTrack.Desktop.ViewModels;

namespace DocuTrack.Desktop.Views;

public partial class ChangePasswordWindow : Window
{
    private readonly ChangePasswordViewModel _viewModel;

    public ChangePasswordWindow(ApiClient api, bool forced = false)
    {
        InitializeComponent();
        _viewModel = new ChangePasswordViewModel(api);
        DataContext = _viewModel;
        _viewModel.Saved += OnSaved;

        if (forced)
        {
            Title = "DocuTrack — Set a new password";
            ForcedNotice.Visibility = Visibility.Visible;
        }
    }

    private void OnSaved()
    {
        DialogResult = true;
    }

    private void OnCurrentPasswordChanged(object sender, RoutedEventArgs e)
    {
        _viewModel.CurrentPassword = CurrentPasswordInput.Password;
    }

    private void OnNewPasswordChanged(object sender, RoutedEventArgs e)
    {
        _viewModel.NewPassword = NewPasswordInput.Password;
    }

    private void OnConfirmPasswordChanged(object sender, RoutedEventArgs e)
    {
        _viewModel.ConfirmPassword = ConfirmPasswordInput.Password;
    }
}
