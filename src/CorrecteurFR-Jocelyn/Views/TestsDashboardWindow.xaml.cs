using System.Windows;
using CorrecteurFRJocelyn.ViewModels;

namespace CorrecteurFRJocelyn.Views;

public partial class TestsDashboardWindow : Window
{
    public TestsDashboardWindow(TestsDashboardViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
