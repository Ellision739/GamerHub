using GamerHub.UI.ViewModels;
using System.Windows;

namespace GamerHub.UI;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
