using System.Collections.ObjectModel;
using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.Services;

namespace CorrecteurFRJocelyn.ViewModels;

public sealed record StatusFilterOption(TestOutcomeStatus? Status, string Label)
{
    public override string ToString() => Label;
}

public sealed class TestsDashboardViewModel : ViewModelBase, IDisposable
{
    private readonly IOllamaService _ollamaService;
    private readonly AppSettings _settings;
    private readonly TestRunnerService _runnerService;
    private readonly TestHistoryService _historyService;
    private readonly Func<string, string, string?> _pickSavePath;
    private readonly Action<TestCaseResult>? _openDiagnostic;
    private readonly List<TestCase> _allTestCases;

    private CancellationTokenSource? _activeCts;
    private TestRunReport? _currentReport;
    private TestCaseResult? _selectedResult;
    private StatusFilterOption _selectedStatusFilter;
    private TestRunReport? _baselineReport;
    private TestRunReport? _compareReport;

    private bool _isRunning;
    private int _progressValue;
    private int _progressMaximum = 100;
    private string _statusMessage = "Prêt à lancer la batterie de tests.";
    private string _comparisonSummary = "Sélectionnez deux campagnes pour comparer les améliorations et les régressions.";

    public TestsDashboardViewModel(
        IOllamaService ollamaService,
        AppSettings settings,
        TestHistoryService historyService,
        Func<string, string, string?> pickSavePath,
        IReadOnlyList<TestCase>? testCases = null,
        Action<TestCaseResult>? openDiagnostic = null)
    {
        _ollamaService = ollamaService;
        _settings = settings;
        _historyService = historyService;
        _pickSavePath = pickSavePath;
        _openDiagnostic = openDiagnostic;
        _runnerService = new TestRunnerService(_ollamaService);
        _allTestCases = (testCases ?? TestCaseRepository.LoadAll()).ToList();

        StatusFilters =
        [
            new StatusFilterOption(null, "Tous les statuts"),
            new StatusFilterOption(TestOutcomeStatus.Reussi, "Réussi"),
            new StatusFilterOption(TestOutcomeStatus.Echoue, "Échoué"),
            new StatusFilterOption(TestOutcomeStatus.AVerifier, "À vérifier"),
            new StatusFilterOption(TestOutcomeStatus.NonExecute, "Non exécuté")
        ];
        _selectedStatusFilter = StatusFilters[0];

        FilteredResults = new ObservableCollection<TestCaseResult>();
        SavedReports = new ObservableCollection<TestRunReport>();
        ComparisonItems = new ObservableCollection<TestComparisonItem>();

        RunAllCommand = new AsyncRelayCommand(() => RunSuiteAsync(null, "Tous"), () => !IsRunning);
        RunCorrigerCommand = new AsyncRelayCommand(() => RunSuiteAsync(CorrectionMode.Corriger, "Corriger"), () => !IsRunning);
        RunReformulerCommand = new AsyncRelayCommand(() => RunSuiteAsync(CorrectionMode.Reformuler, "Reformuler"), () => !IsRunning);
        RunProfessionnelCommand = new AsyncRelayCommand(() => RunSuiteAsync(CorrectionMode.Professionnel, "Professionnel"), () => !IsRunning);
        CancelCommand = new RelayCommand(CancelRun, () => IsRunning);
        ExportJsonCommand = new RelayCommand(ExportJson, () => _currentReport is not null && !IsRunning);
        ExportCsvCommand = new RelayCommand(ExportCsv, () => _currentReport is not null && !IsRunning);
        CompareRunsCommand = new RelayCommand(CompareSelectedRuns, () => BaselineReport is not null && CompareReport is not null);
        OpenDiagnosticCommand = new RelayCommand(() =>
        {
            if (SelectedResult is not null)
            {
                _openDiagnostic?.Invoke(SelectedResult);
            }
        }, () => SelectedResult is not null);

        LoadHistory();
    }

    public IReadOnlyList<StatusFilterOption> StatusFilters { get; }
    public ObservableCollection<TestCaseResult> FilteredResults { get; }
    public ObservableCollection<TestRunReport> SavedReports { get; }
    public ObservableCollection<TestComparisonItem> ComparisonItems { get; }

    public int TotalTests => _currentReport?.Summary.TotalCount ?? _allTestCases.Count;
    public int PassedTests => _currentReport?.Summary.PassedCount ?? 0;
    public int FailedTests => _currentReport?.Summary.FailedCount ?? 0;
    public int ManualReviewTests => _currentReport?.Summary.ManualReviewCount ?? 0;
    public string SuccessRateText => _currentReport is { Summary.ExecutedCount: > 0 }
        ? $"{_currentReport.Summary.SuccessRatePercent:F1} %"
        : "—";
    public string TotalDurationText => _currentReport is { Summary.ExecutedCount: > 0 }
        ? $"{_currentReport.Summary.TotalDurationMs / 1000.0:F1} s"
        : "—";
    public string AverageResponseText => _currentReport is { Summary.ExecutedCount: > 0 }
        ? $"{_currentReport.Summary.AverageResponseMs / 1000.0:F2} s"
        : "—";

    public string DatasetSummary => $"{_allTestCases.Count} cas de test locaux (aucune modification de la base SQLite utilisateur)";

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public int ProgressValue
    {
        get => _progressValue;
        set => SetProperty(ref _progressValue, value);
    }

    public int ProgressMaximum
    {
        get => _progressMaximum;
        set => SetProperty(ref _progressMaximum, Math.Max(1, value));
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public StatusFilterOption SelectedStatusFilter
    {
        get => _selectedStatusFilter;
        set
        {
            if (SetProperty(ref _selectedStatusFilter, value))
            {
                ApplyResultsFilter();
            }
        }
    }

    public TestCaseResult? SelectedResult
    {
        get => _selectedResult;
        set
        {
            if (SetProperty(ref _selectedResult, value))
            {
                OnPropertyChanged(nameof(HasSelectedResult));
                OpenDiagnosticCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasSelectedResult => SelectedResult is not null;

    public TestRunReport? BaselineReport
    {
        get => _baselineReport;
        set
        {
            if (SetProperty(ref _baselineReport, value))
            {
                CompareRunsCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public TestRunReport? CompareReport
    {
        get => _compareReport;
        set
        {
            if (SetProperty(ref _compareReport, value))
            {
                CompareRunsCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string ComparisonSummary
    {
        get => _comparisonSummary;
        private set => SetProperty(ref _comparisonSummary, value);
    }

    public AsyncRelayCommand RunAllCommand { get; }
    public AsyncRelayCommand RunCorrigerCommand { get; }
    public AsyncRelayCommand RunReformulerCommand { get; }
    public AsyncRelayCommand RunProfessionnelCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand ExportJsonCommand { get; }
    public RelayCommand ExportCsvCommand { get; }
    public RelayCommand CompareRunsCommand { get; }
    public RelayCommand OpenDiagnosticCommand { get; }

    public void LoadReport(TestRunReport report)
    {
        _currentReport = report;
        ApplyResultsFilter();
        NotifyKpis();
        ExportJsonCommand.RaiseCanExecuteChanged();
        ExportCsvCommand.RaiseCanExecuteChanged();
    }

    private async Task RunSuiteAsync(CorrectionMode? modeFilter, string label)
    {
        if (IsRunning)
        {
            return;
        }

        var cases = modeFilter.HasValue
            ? _allTestCases.Where(c => c.Mode == modeFilter.Value).ToList()
            : _allTestCases.ToList();

        if (cases.Count == 0)
        {
            StatusMessage = "Aucun cas de test trouvé pour ce mode.";
            return;
        }

        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();

        IsRunning = true;
        ProgressValue = 0;
        ProgressMaximum = cases.Count;
        FilteredResults.Clear();
        SelectedResult = null;
        StatusMessage = $"Vérification d'Ollama et lancement ({cases.Count} tests — {label})...";

        try
        {
            var availability = await _ollamaService.CheckAvailabilityAsync(_settings, _activeCts.Token);
            if (availability.State != OllamaConnectionState.Pret)
            {
                StatusMessage = availability.Message.Replace("\n", " ");
                return;
            }

            var progress = new Progress<(int Completed, int Total, TestCaseResult LastResult)>(update =>
            {
                ProgressValue = update.Completed;
                StatusMessage = $"Test {update.Completed}/{update.Total} — {update.LastResult.Id} ({update.LastResult.StatusLabel})";
                if (SelectedStatusFilter.Status is null || SelectedStatusFilter.Status == update.LastResult.Status)
                {
                    FilteredResults.Add(update.LastResult);
                }
            });

            var report = await _runnerService.RunAsync(cases, _settings, label, progress, _activeCts.Token);
            _currentReport = report;
            _historyService.SaveReport(report);

            LoadHistory();
            ApplyResultsFilter();
            NotifyKpis();

            StatusMessage = _activeCts.IsCancellationRequested
                ? $"Campagne annulée ({report.Summary.ExecutedCount}/{report.Summary.TotalCount} exécutés)."
                : $"Campagne terminée : {report.Summary.PassedCount} réussi(s), {report.Summary.FailedCount} échoué(s), {report.Summary.ManualReviewCount} à vérifier.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Campagne annulée.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erreur : {ex.Message}";
        }
        finally
        {
            IsRunning = false;
            _activeCts?.Dispose();
            _activeCts = null;
            RaiseCommandStates();
        }
    }

    private void CancelRun()
    {
        if (_activeCts is { IsCancellationRequested: false })
        {
            StatusMessage = "Annulation des tests en cours...";
            _activeCts.Cancel();
        }
    }

    private void ApplyResultsFilter()
    {
        FilteredResults.Clear();
        if (_currentReport is null)
        {
            return;
        }

        var filter = SelectedStatusFilter?.Status;
        foreach (var item in _currentReport.Results)
        {
            if (filter is null || item.Status == filter.Value)
            {
                FilteredResults.Add(item);
            }
        }

        SelectedResult = FilteredResults.FirstOrDefault();
    }

    private void LoadHistory()
    {
        SavedReports.Clear();
        foreach (var r in _historyService.LoadAll())
        {
            SavedReports.Add(r);
        }

        if (_currentReport is null && SavedReports.Count > 0)
        {
            _currentReport = SavedReports[0];
            ApplyResultsFilter();
            NotifyKpis();
        }

        if (SavedReports.Count >= 2)
        {
            CompareReport ??= SavedReports[0];
            BaselineReport ??= SavedReports[1];
        }
        else if (SavedReports.Count == 1)
        {
            CompareReport ??= SavedReports[0];
        }
    }

    private void CompareSelectedRuns()
    {
        if (BaselineReport is null || CompareReport is null)
        {
            return;
        }

        var comparison = TestHistoryService.CompareRuns(BaselineReport, CompareReport);
        ComparisonItems.Clear();
        foreach (var item in comparison.Improvements.Concat(comparison.Regressions))
        {
            ComparisonItems.Add(item);
        }

        ComparisonSummary =
            $"Améliorations : {comparison.Improvements.Count} • Régressions : {comparison.Regressions.Count} • Inchangés : {comparison.UnchangedCount}";
    }

    private void ExportJson()
    {
        if (_currentReport is null) return;
        string defaultName = $"rapport_tests_{_currentReport.Timestamp:yyyyMMdd_HHmmss}.json";
        string? path = _pickSavePath(defaultName, "Fichier JSON (*.json)|*.json");
        if (string.IsNullOrWhiteSpace(path)) return;

        TestReportExporter.ExportJson(_currentReport, path);
        StatusMessage = $"Rapport JSON exporté : {System.IO.Path.GetFileName(path)}";
    }

    private void ExportCsv()
    {
        if (_currentReport is null) return;
        string defaultName = $"rapport_tests_{_currentReport.Timestamp:yyyyMMdd_HHmmss}.csv";
        string? path = _pickSavePath(defaultName, "Fichier CSV (*.csv)|*.csv");
        if (string.IsNullOrWhiteSpace(path)) return;

        TestReportExporter.ExportCsv(_currentReport, path);
        StatusMessage = $"Rapport CSV exporté : {System.IO.Path.GetFileName(path)}";
    }

    private void NotifyKpis()
    {
        OnPropertyChanged(nameof(TotalTests));
        OnPropertyChanged(nameof(PassedTests));
        OnPropertyChanged(nameof(FailedTests));
        OnPropertyChanged(nameof(ManualReviewTests));
        OnPropertyChanged(nameof(SuccessRateText));
        OnPropertyChanged(nameof(TotalDurationText));
        OnPropertyChanged(nameof(AverageResponseText));
    }

    private void RaiseCommandStates()
    {
        RunAllCommand.RaiseCanExecuteChanged();
        RunCorrigerCommand.RaiseCanExecuteChanged();
        RunReformulerCommand.RaiseCanExecuteChanged();
        RunProfessionnelCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
        ExportJsonCommand.RaiseCanExecuteChanged();
        ExportCsvCommand.RaiseCanExecuteChanged();
    }

    public void Dispose()
    {
        _activeCts?.Cancel();
        _activeCts?.Dispose();
    }
}
