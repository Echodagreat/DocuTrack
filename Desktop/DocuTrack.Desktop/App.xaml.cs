using System.Windows;
using System.Windows.Threading;
using DocuTrack.Desktop.Services;
using DocuTrack.Desktop.ViewModels;
using DocuTrack.Desktop.Views;

namespace DocuTrack.Desktop;

public partial class App : Application
{
    public static AppSettings Settings { get; private set; } = new();

    public static ApiClient Api { get; private set; } = null!;

    public static SessionService Session { get; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Settings = AppSettings.Load();
        Api = new ApiClient(Settings);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        ShowLoginWindow();
    }

    /// <summary>
    /// Opens the sign-in window. Any existing session is cleared first so a
    /// signed-out user can never keep using an old token.
    /// </summary>
    public static void ShowLoginWindow()
    {
        Session.Clear();
        Api.SetToken(null);

        var viewModel = new LoginViewModel(Api, Session);
        var loginWindow = new LoginWindow
        {
            DataContext = viewModel
        };

        viewModel.LoginSucceeded += () =>
        {
            if (Session.CurrentUser?.MustChangePassword == true)
            {
                var forced = new ChangePasswordWindow(Api, forced: true)
                {
                    Owner = loginWindow
                };

                if (forced.ShowDialog() != true)
                {
                    Session.Clear();
                    Api.SetToken(null);
                    return;
                }

                Session.Clear();
                Api.SetToken(null);
                MessageBox.Show(
                    "Your temporary password has been replaced. Sign in again with your new password.",
                    "Password updated",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var shellViewModel = new MainViewModel(Api, Session);
            var shell = new MainWindow
            {
                DataContext = shellViewModel
            };

            shellViewModel.LoggedOut += () =>
            {
                ShowLoginWindow();
                shell.Close();
            };

            shell.Show();
            loginWindow.Close();
        };

        Current.MainWindow = loginWindow;
        loginWindow.Show();
    }

    private void OnDispatcherUnhandledException(
        object sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            "DocuTrack encountered an unexpected error:\n\n" + e.Exception.Message +
            "\n\nThe application will stay open so you can sign in again.",
            "DocuTrack",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        e.Handled = true;
    }
}
