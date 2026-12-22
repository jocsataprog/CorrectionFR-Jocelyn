using System.Windows;
using CorrecteurFRJocelyn.ViewModels;

namespace CorrecteurFRJocelyn.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => OriginalTextBox.Focus();
    }
}
