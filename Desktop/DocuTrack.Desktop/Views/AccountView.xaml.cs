using System.Windows;
using System.Windows.Controls;
using DocuTrack.Desktop.ViewModels;

namespace DocuTrack.Desktop.Views;

public partial class AccountView : UserControl
{
    public AccountView()
    {
        InitializeComponent();
    }

    private void OnChangePassword(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this)?.DataContext is MainViewModel main &&
            main.ChangePasswordCommand.CanExecute(null))
        {
            main.ChangePasswordCommand.Execute(null);
        }
    }
}
