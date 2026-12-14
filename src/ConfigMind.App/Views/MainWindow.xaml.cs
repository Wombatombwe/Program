using System.Windows;
using ConfigMind.App.ViewModels;

namespace ConfigMind.App.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
