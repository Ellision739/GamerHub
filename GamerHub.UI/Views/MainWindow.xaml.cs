using GamerHub.UI.ViewModels;
using System.Windows;

namespace GamerHub.UI;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        if (viewModel != null)
        {
            Loaded += async (s, e) => await viewModel.LoadGamesAsync();
        }   
    }
}