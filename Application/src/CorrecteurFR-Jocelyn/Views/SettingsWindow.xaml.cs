using System.Windows;
using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.ViewModels;

namespace CorrecteurFRJocelyn.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;

    public AppSettings? ResultSettings { get; private set; }

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void OmniRouteApiKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        _viewModel.SetPendingApiKey(OmniRouteApiKeyBox.Password);
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.SetPendingApiKey(OmniRouteApiKeyBox.Password);
        var validated = _viewModel.BuildValidatedSettings();
        if (validated is null)
        {
            return;
        }

        ResultSettings = validated;
        DialogResult = true;
        Close();
    }
}
