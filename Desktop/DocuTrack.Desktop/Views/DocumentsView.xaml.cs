using System.Windows;
using System.Windows.Controls;
using DocuTrack.Desktop.ViewModels;

namespace DocuTrack.Desktop.Views;

public partial class DocumentsView : UserControl
{
    private bool _loaded;

    public DocumentsView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded || DataContext is not DocumentsViewModel viewModel)
        {
            return;
        }

        _loaded = true;
        await viewModel.LoadAsync();
    }

    private void OnChooseFile(object sender, RoutedEventArgs e)
    {
        if (DataContext is DocumentsViewModel viewModel)
        {
            viewModel.ChooseFile();
        }
    }
}
