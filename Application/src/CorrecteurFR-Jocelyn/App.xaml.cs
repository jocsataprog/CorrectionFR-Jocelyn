using System.Windows;
using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.Services;
using CorrecteurFRJocelyn.ViewModels;
using CorrecteurFRJocelyn.Views;

namespace CorrecteurFRJocelyn;

public partial class App : Application
{
    private OllamaService? _ollamaService;
    private OmniRouteService? _omniRouteService;
    private SecureCredentialService? _credentialService;
    private MainViewModel? _mainViewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _ollamaService = new OllamaService();
        _omniRouteService = new OmniRouteService();
        _credentialService = new SecureCredentialService();
        var settingsService = new SettingsService();
        var historyService = new HistoryService();
        var learningService = new LearningDatabaseService();

        MainWindow? mainWindow = null;

        _mainViewModel = new MainViewModel(
            _ollamaService,
            _omniRouteService,
            _credentialService,
            settingsService,
            historyService,
            learningService,
            ApplyTheme,
            confirmAction: message =>
                MessageBox.Show(
                    mainWindow,
                    message,
                    "Confirmation",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question,
                    MessageBoxResult.No) == MessageBoxResult.Yes,
            openSettingsDialog: currentSettings =>
            {
                var vm = new SettingsViewModel(currentSettings, _omniRouteService, _credentialService);
                var window = new SettingsWindow(vm)
                {
                    Owner = mainWindow
                };
                return window.ShowDialog() == true ? window.ResultSettings : null;
            },
            openCompareDialog: (original, corrected) =>
            {
                var window = new CompareWindow(original, corrected, _mainViewModel!.EditorFontSize)
                {
                    Owner = mainWindow
                };
                window.ShowDialog();
            },
            openHistoryDialog: (service, onSelect) =>
            {
                var vm = new HistoryViewModel(service, _mainViewModel!.IsHistoryEnabled);
                var window = new HistoryWindow(vm)
                {
                    Owner = mainWindow
                };
                if (window.ShowDialog() == true && window.ChosenEntry is not null)
                {
                    onSelect(window.ChosenEntry);
                }
            },
            openLearningDialog: service =>
            {
                LearningWindow? learningWin = null;
                var vm = new LearningViewModel(
                    service,
                    message => MessageBox.Show(
                        (Window?)learningWin ?? mainWindow,
                        message,
                        "Confirmation",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question,
                        MessageBoxResult.No) == MessageBoxResult.Yes);
                learningWin = new LearningWindow(vm)
                {
                    Owner = mainWindow
                };
                learningWin.ShowDialog();
            },
            openTestsDashboard: currentSettings =>
            {
                var historySvc = new TestHistoryService();
                TestsDashboardWindow? dashWin = null;
                using var vm = new TestsDashboardViewModel(
                    _ollamaService,
                    currentSettings,
                    historySvc,
                    pickSavePath: (defaultName, filter) =>
                    {
                        var dialog = new Microsoft.Win32.SaveFileDialog
                        {
                            FileName = defaultName,
                            Filter = filter,
                            Title = "Exporter le rapport de tests"
                        };
                        return dialog.ShowDialog((Window?)dashWin ?? mainWindow) == true ? dialog.FileName : null;
                    },
                    openDiagnostic: result =>
                    {
                        var diagWin = new TestDiagnosticWindow(result)
                        {
                            Owner = (Window?)dashWin ?? mainWindow
                        };
                        diagWin.ShowDialog();
                    });
                dashWin = new TestsDashboardWindow(vm)
                {
                    Owner = mainWindow
                };
                dashWin.ShowDialog();
            },
            copyToClipboard: text => Clipboard.SetText(text));

        mainWindow = new MainWindow(_mainViewModel);
        MainWindow = mainWindow;
        mainWindow.Show();

        _ = _mainViewModel.InitializeAsync();
    }

    public static void ApplyTheme(AppTheme theme)
    {
        if (Current is null)
        {
            return;
        }

        var merged = Current.Resources.MergedDictionaries;
        if (merged.Count == 0)
        {
            return;
        }

        string source = theme == AppTheme.Sombre
            ? "Themes/DarkTheme.xaml"
            : "Themes/LightTheme.xaml";

        merged[0] = new ResourceDictionary { Source = new Uri(source, UriKind.Relative) };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _mainViewModel?.Dispose();
        _omniRouteService?.Dispose();
        _ollamaService?.Dispose();
        base.OnExit(e);
    }
}
