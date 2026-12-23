using System.Windows;
using CorrecteurFRJocelyn.ViewModels;

namespace CorrecteurFRJocelyn.Views;

public partial class LearningWindow : Window
{
    public LearningWindow(LearningViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
