using System.Windows;
using System.Windows.Input;
using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.ViewModels;

namespace CorrecteurFRJocelyn.Views;

public partial class HistoryWindow : Window
{
    private readonly HistoryViewModel _viewModel;

    public HistoryEntry? ChosenEntry { get; private set; }

    public HistoryWindow(HistoryViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void LoadButton_Click(object sender, RoutedEventArgs e)
    {
        ChooseSelected();
    }

    private void CopyDetailButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedEntry is null)
        {
            return;
        }

        try
        {
            Clipboard.SetText(_viewModel.SelectedEntry.CorrectedText);
            _viewModel.CopyButtonLabel = "Copié";
        }
        catch
        {
            // Ignorer si le presse-papiers est verrouillé temporairement.
        }
    }

    private void ListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        ChooseSelected();
    }

    private void ChooseSelected()
    {
        if (_viewModel.SelectedEntry is null)
        {
            return;
        }

        ChosenEntry = _viewModel.SelectedEntry;
        DialogResult = true;
        Close();
    }
}
