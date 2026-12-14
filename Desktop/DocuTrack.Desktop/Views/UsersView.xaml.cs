using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DocuTrack.Desktop.ViewModels;

namespace DocuTrack.Desktop.Views;

public partial class UsersView : UserControl
{
    public UsersView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not UsersViewModel viewModel)
        {
            return;
        }

        await viewModel.InitializeAsync();
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not UsersViewModel viewModel)
        {
            return;
        }

        if (viewModel.RefreshCommand.CanExecute(null))
        {
            viewModel.RefreshCommand.Execute(null);
        }

        e.Handled = true;
    }

    private void OnEditorPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is UsersViewModel viewModel && sender is PasswordBox passwordBox)
        {
            viewModel.EditorPassword = passwordBox.Password;
        }
    }

    private void OnEditorPasswordVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is PasswordBox passwordBox && passwordBox.IsVisible)
        {
            passwordBox.Clear();
        }
    }

    private void OnResetPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is UsersViewModel viewModel && sender is PasswordBox passwordBox)
        {
            viewModel.ResetPasswordValue = passwordBox.Password;
        }
    }

    private void OnResetPasswordVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is PasswordBox passwordBox && passwordBox.IsVisible)
        {
            passwordBox.Clear();
        }
    }
}
