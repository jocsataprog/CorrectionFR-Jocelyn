using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.Services;

namespace CorrecteurFRJocelyn.ViewModels;

public sealed class MainViewModel : ViewModelBase, IDisposable
{
    private readonly IOllamaService _ollamaService;
    private readonly SettingsService _settingsService;
    private readonly HistoryService _historyService;
    private readonly LearningDatabaseService _learningService;
    private readonly Action<AppTheme> _applyTheme;
    private readonly Func<string, bool> _confirmAction;
    private readonly Func<AppSettings, AppSettings?> _openSettingsDialog;
    private readonly Action<string, string> _openCompareDialog;
    private readonly Action<HistoryService, Action<HistoryEntry>> _openHistoryDialog;
    private readonly Action<LearningDatabaseService> _openLearningDialog;
    private readonly Action<AppSettings> _openTestsDashboard;
    private readonly Action<string> _copyToClipboard;

    private readonly DispatcherTimer _elapsedTimer;
    private readonly Stopwatch _processingStopwatch = new();
    private CancellationTokenSource? _activeCts;

    private AppSettings _settings;
    private string _originalText = string.Empty;
    private string _correctedText = string.Empty;
    private string _statusMessage = "Prêt.";
    private string _durationText = "Durée : —";
    private OllamaStatus _ollamaStatus = OllamaStatus.Checking;
    private bool _isBusy;
    private bool _isCheckingOllama;
    private string? _errorBannerMessage;
    private CorrectionMode _lastUsedMode;
    private bool _isDarkTheme;

    public MainViewModel(
        IOllamaService ollamaService,
        SettingsService settingsService,
        HistoryService historyService,
        LearningDatabaseService learningService,
        Action<AppTheme> applyTheme,
        Func<string, bool> confirmAction,
        Func<AppSettings, AppSettings?> openSettingsDialog,
        Action<string, string> openCompareDialog,
        Action<HistoryService, Action<HistoryEntry>> openHistoryDialog,
        Action<LearningDatabaseService> openLearningDialog,
        Action<AppSettings> openTestsDashboard,
        Action<string> copyToClipboard)
    {
        _ollamaService = ollamaService;
        _settingsService = settingsService;
        _historyService = historyService;
        _learningService = learningService;
        _applyTheme = applyTheme;
        _confirmAction = confirmAction;
        _openSettingsDialog = openSettingsDialog;
        _openCompareDialog = openCompareDialog;
        _openHistoryDialog = openHistoryDialog;
        _openLearningDialog = openLearningDialog;
        _openTestsDashboard = openTestsDashboard;
        _copyToClipboard = copyToClipboard;

        _settings = _settingsService.Load();
        _lastUsedMode = _settings.DefaultMode;
        _isDarkTheme = _settings.Theme == AppTheme.Sombre;

        _elapsedTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _elapsedTimer.Tick += (_, _) =>
        {
            DurationText = $"Traitement : {_processingStopwatch.Elapsed.TotalSeconds:F1} s";
        };

        CorrectCommand = new AsyncRelayCommand(() => RunModeAsync(CorrectionMode.Corriger), CanRunCorrection);
        RephraseCommand = new AsyncRelayCommand(() => RunModeAsync(CorrectionMode.Reformuler), CanRunCorrection);
        ProfessionalCommand = new AsyncRelayCommand(() => RunModeAsync(CorrectionMode.Professionnel), CanRunCorrection);
        DefaultActionCommand = new AsyncRelayCommand(() => RunModeAsync(_settings.DefaultMode), CanRunCorrection);

        CancelCommand = new RelayCommand(CancelActiveRequest, () => IsBusy);
        CopyCommand = new RelayCommand(CopyResult, () => !string.IsNullOrEmpty(CorrectedText));
        ClearCommand = new RelayCommand(ClearTexts, () => !IsBusy && (!string.IsNullOrEmpty(OriginalText) || !string.IsNullOrEmpty(CorrectedText)));
        CompareCommand = new RelayCommand(OpenCompare, () => !string.IsNullOrEmpty(OriginalText) && !string.IsNullOrEmpty(CorrectedText));
        CheckOllamaCommand = new AsyncRelayCommand(CheckOllamaAsync, () => !_isCheckingOllama);
        OpenSettingsCommand = new RelayCommand(OpenSettings);
        OpenHistoryCommand = new RelayCommand(OpenHistory);
        OpenLearningCommand = new RelayCommand(OpenLearning);
        OpenTestsDashboardCommand = new RelayCommand(() => _openTestsDashboard(_settings.Clone()));
        ValidateAndSaveCommand = new RelayCommand(ValidateAndSave, CanValidateAndSave);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        DismissErrorCommand = new RelayCommand(() => ErrorBannerMessage = null);
    }

    public AppSettings Settings => _settings;

    public string OriginalText
    {
        get => _originalText;
        set
        {
            if (SetProperty(ref _originalText, value))
            {
                OnPropertyChanged(nameof(OriginalStats));
                RaiseCommandStates();
            }
        }
    }

    public string CorrectedText
    {
        get => _correctedText;
        set
        {
            if (SetProperty(ref _correctedText, value))
            {
                OnPropertyChanged(nameof(CorrectedStats));
                RaiseCommandStates();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public string DurationText
    {
        get => _durationText;
        set => SetProperty(ref _durationText, value);
    }

    public OllamaStatus OllamaStatus
    {
        get => _ollamaStatus;
        private set
        {
            if (SetProperty(ref _ollamaStatus, value))
            {
                OnPropertyChanged(nameof(OllamaBadgeText));
                OnPropertyChanged(nameof(OllamaState));
            }
        }
    }

    public OllamaConnectionState OllamaState => _ollamaStatus.State;

    public string OllamaBadgeText => _ollamaStatus.State switch
    {
        OllamaConnectionState.Verification => "Vérification...",
        OllamaConnectionState.Pret => $"Connecté • {_settings.ModelName}",
        OllamaConnectionState.OllamaIndisponible => "Ollama hors ligne",
        OllamaConnectionState.ModeleIntrouvable => "Modèle introuvable",
        _ => "Erreur Ollama"
    };

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        private set
        {
            if (SetProperty(ref _isDarkTheme, value))
            {
                OnPropertyChanged(nameof(ThemeButtonLabel));
            }
        }
    }

    public string ThemeButtonLabel => IsDarkTheme ? "Thème clair" : "Thème sombre";

    public double EditorFontSize => _settings.FontSize;

    public string? ErrorBannerMessage
    {
        get => _errorBannerMessage;
        private set
        {
            if (SetProperty(ref _errorBannerMessage, value))
            {
                OnPropertyChanged(nameof(HasErrorBanner));
            }
        }
    }

    public bool HasErrorBanner => !string.IsNullOrWhiteSpace(_errorBannerMessage);

    public bool IsHistoryEnabled => _settings.HistoryEnabled;

    public string OriginalStats => FormatStats(OriginalText);

    public string CorrectedStats => FormatStats(CorrectedText);

    public string LastModeLabel => $"Dernier mode : {_lastUsedMode.ToDisplayName()}";

    public string DefaultModeHint => $"Ctrl+Entrée : {_settings.DefaultMode.ToDisplayName()}";

    public AsyncRelayCommand CorrectCommand { get; }
    public AsyncRelayCommand RephraseCommand { get; }
    public AsyncRelayCommand ProfessionalCommand { get; }
    public AsyncRelayCommand DefaultActionCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand CopyCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand CompareCommand { get; }
    public AsyncRelayCommand CheckOllamaCommand { get; }
    public RelayCommand OpenSettingsCommand { get; }
    public RelayCommand OpenHistoryCommand { get; }
    public RelayCommand OpenLearningCommand { get; }
    public RelayCommand OpenTestsDashboardCommand { get; }
    public RelayCommand ValidateAndSaveCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand DismissErrorCommand { get; }

    public async Task InitializeAsync()
    {
        _applyTheme(_settings.Theme);
        await CheckOllamaAsync();
    }

    public async Task CheckOllamaAsync()
    {
        if (_isCheckingOllama)
        {
            return;
        }

        _isCheckingOllama = true;
        CheckOllamaCommand.RaiseCanExecuteChanged();
        OllamaStatus = OllamaStatus.Checking;

        try
        {
            var status = await _ollamaService.CheckAvailabilityAsync(_settings);
            OllamaStatus = status;

            if (status.State == OllamaConnectionState.Pret)
            {
                ErrorBannerMessage = null;
                if (!IsBusy)
                {
                    StatusMessage = $"Prêt — Modèle local : {_settings.ModelName}";
                }
            }
            else
            {
                ErrorBannerMessage = status.Message;
                StatusMessage = status.Message.Replace("\n", " ");
            }
        }
        finally
        {
            _isCheckingOllama = false;
            CheckOllamaCommand.RaiseCanExecuteChanged();
        }
    }

    private bool CanRunCorrection() => !IsBusy && !string.IsNullOrWhiteSpace(OriginalText);

    private async Task RunModeAsync(CorrectionMode mode)
    {
        if (IsBusy)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(OriginalText))
        {
            StatusMessage = "Veuillez saisir un texte à traiter.";
            return;
        }

        // Ne jamais modifier le texte original.
        string sourceText = OriginalText;

        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();
        var token = _activeCts.Token;

        IsBusy = true;
        ErrorBannerMessage = null;
        _lastUsedMode = mode;
        OnPropertyChanged(nameof(LastModeLabel));

        StatusMessage = mode switch
        {
            CorrectionMode.Corriger => "Correction en cours...",
            CorrectionMode.Reformuler => "Reformulation en cours...",
            CorrectionMode.Professionnel => "Mise en forme professionnelle en cours...",
            _ => "Traitement en cours..."
        };

        _processingStopwatch.Restart();
        _elapsedTimer.Start();
        DurationText = "Traitement : 0,0 s";

        try
        {
            // Vérification rapide si Ollama était précédemment indisponible
            if (OllamaStatus.State != OllamaConnectionState.Pret)
            {
                var check = await _ollamaService.CheckAvailabilityAsync(_settings, token);
                OllamaStatus = check;
                if (check.State != OllamaConnectionState.Pret)
                {
                    ErrorBannerMessage = check.Message;
                    StatusMessage = check.Message.Replace("\n", " ");
                    DurationText = "Durée : —";
                    return;
                }
            }

            // Recherche des exemples validés pertinents UNIQUEMENT dans le mode actif.
            var relevantExamples = _learningService.FindRelevantExamples(mode, sourceText, maxResults: 4);

            var result = await _ollamaService.ProcessTextAsync(
                sourceText,
                mode,
                _settings,
                token,
                relevantExamples);

            if (relevantExamples.Count > 0)
            {
                _learningService.IncrementUsage(relevantExamples.Select(e => e.Id));
            }

            // Vérification déterministe de préservation des informations sensibles (sans modification automatique)
            var entityReport = SensitiveEntityGuard.Inspect(sourceText, result.Text);

            CorrectedText = result.Text;
            OllamaStatus = OllamaStatus.Ready(_settings.ModelName);
            DurationText = $"Durée : {result.Elapsed.TotalSeconds:F2} s";

            if (entityReport.HasIssues)
            {
                ErrorBannerMessage = $"Alerte : information sensible potentiellement modifiée — {entityReport.Summary}. Le texte original est préservé à gauche.";
                StatusMessage = "Vérification manuelle recommandée (information sensible modifiée).";
            }
            else
            {
                StatusMessage = relevantExamples.Count > 0
                    ? $"{mode.ToDisplayName()} terminé ({relevantExamples.Count} exemple{(relevantExamples.Count > 1 ? "s" : "")} mémorisé{(relevantExamples.Count > 1 ? "s" : "")} réutilisé{(relevantExamples.Count > 1 ? "s" : "")})."
                    : $"{mode.ToDisplayName()} terminé avec succès.";
            }

            if (_settings.HistoryEnabled)
            {
                _historyService.Add(new HistoryEntry
                {
                    Mode = mode,
                    OriginalText = sourceText,
                    CorrectedText = result.Text,
                    DurationSeconds = result.Elapsed.TotalSeconds
                }, historyEnabled: true);
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Requête annulée.";
            DurationText = $"Annulé après {_processingStopwatch.Elapsed.TotalSeconds:F1} s";
        }
        catch (TimeoutException ex)
        {
            ErrorBannerMessage = ex.Message;
            StatusMessage = "Délai d'attente dépassé.";
            DurationText = $"Expiré après {_processingStopwatch.Elapsed.TotalSeconds:F1} s";
        }
        catch (InvalidOperationException ex)
        {
            ErrorBannerMessage = ex.Message;
            StatusMessage = ex.Message.Replace("\n", " ");
            if (ex.Message.Contains("n'est pas disponible", StringComparison.OrdinalIgnoreCase))
            {
                OllamaStatus = OllamaStatus.Unavailable;
            }
            else if (ex.Message.Contains("introuvable", StringComparison.OrdinalIgnoreCase))
            {
                OllamaStatus = OllamaStatus.ModelNotFound;
            }
            DurationText = "Durée : —";
        }
        catch (Exception)
        {
            ErrorBannerMessage = "Une erreur inattendue est survenue pendant le traitement local.";
            StatusMessage = "Erreur pendant le traitement.";
            DurationText = "Durée : —";
        }
        finally
        {
            _elapsedTimer.Stop();
            _processingStopwatch.Stop();
            IsBusy = false;
            _activeCts?.Dispose();
            _activeCts = null;
        }
    }

    private void CancelActiveRequest()
    {
        if (_activeCts is { IsCancellationRequested: false })
        {
            StatusMessage = "Annulation en cours...";
            _activeCts.Cancel();
        }
    }

    private void CopyResult()
    {
        if (string.IsNullOrEmpty(CorrectedText))
        {
            return;
        }

        try
        {
            _copyToClipboard(CorrectedText);
            StatusMessage = "Texte corrigé copié dans le presse-papiers.";
        }
        catch
        {
            ErrorBannerMessage = "Impossible d'accéder au presse-papiers.";
            StatusMessage = "Échec de la copie dans le presse-papiers.";
        }
    }

    private void ClearTexts()
    {
        if (string.IsNullOrEmpty(OriginalText) && string.IsNullOrEmpty(CorrectedText))
        {
            return;
        }

        bool confirmed = _confirmAction("Voulez-vous vraiment effacer les deux zones de texte ?");
        if (!confirmed)
        {
            return;
        }

        OriginalText = string.Empty;
        CorrectedText = string.Empty;
        ErrorBannerMessage = null;
        DurationText = "Durée : —";
        StatusMessage = "Zones de texte effacées.";
    }

    private void OpenCompare()
    {
        if (string.IsNullOrEmpty(OriginalText) || string.IsNullOrEmpty(CorrectedText))
        {
            return;
        }

        _openCompareDialog(OriginalText, CorrectedText);
    }

    private void OpenSettings()
    {
        var updated = _openSettingsDialog(_settings.Clone());
        if (updated is null)
        {
            return;
        }

        bool serverOrModelChanged =
            !string.Equals(updated.OllamaServerUrl, _settings.OllamaServerUrl, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(updated.ModelName, _settings.ModelName, StringComparison.OrdinalIgnoreCase);

        _settings = SettingsService.Normalize(updated);
        _settingsService.Save(_settings);

        IsDarkTheme = _settings.Theme == AppTheme.Sombre;
        _applyTheme(_settings.Theme);

        OnPropertyChanged(nameof(EditorFontSize));
        OnPropertyChanged(nameof(IsHistoryEnabled));
        OnPropertyChanged(nameof(DefaultModeHint));
        OnPropertyChanged(nameof(OllamaBadgeText));
        StatusMessage = "Paramètres enregistrés.";

        if (serverOrModelChanged)
        {
            _ = CheckOllamaAsync();
        }
    }

    private void OpenHistory()
    {
        _openHistoryDialog(_historyService, entry =>
        {
            OriginalText = entry.OriginalText;
            CorrectedText = entry.CorrectedText;
            _lastUsedMode = entry.Mode;
            OnPropertyChanged(nameof(LastModeLabel));
            DurationText = $"Durée : {entry.DurationSeconds:F2} s";
            StatusMessage = "Entrée d'historique chargée.";
        });
    }

    private void OpenLearning()
    {
        _openLearningDialog(_learningService);
    }

    private bool CanValidateAndSave() =>
        !IsBusy &&
        !string.IsNullOrWhiteSpace(OriginalText) &&
        !string.IsNullOrWhiteSpace(CorrectedText);

    private void ValidateAndSave()
    {
        if (!CanValidateAndSave())
        {
            return;
        }

        try
        {
            _learningService.SaveValidatedExample(_lastUsedMode, OriginalText, CorrectedText);
            StatusMessage = $"Exemple validé et mémorisé dans le mode « {_lastUsedMode.ToDisplayName()} ».";
        }
        catch
        {
            ErrorBannerMessage = "Impossible d'enregistrer l'exemple dans la base locale SQLite.";
            StatusMessage = "Échec de l'enregistrement de l'exemple.";
        }
    }

    private void ToggleTheme()
    {
        _settings.Theme = _settings.Theme == AppTheme.Clair ? AppTheme.Sombre : AppTheme.Clair;
        _settingsService.Save(_settings);
        IsDarkTheme = _settings.Theme == AppTheme.Sombre;
        _applyTheme(_settings.Theme);
    }

    private void RaiseCommandStates()
    {
        CorrectCommand.RaiseCanExecuteChanged();
        RephraseCommand.RaiseCanExecuteChanged();
        ProfessionalCommand.RaiseCanExecuteChanged();
        DefaultActionCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
        CopyCommand.RaiseCanExecuteChanged();
        ClearCommand.RaiseCanExecuteChanged();
        CompareCommand.RaiseCanExecuteChanged();
        ValidateAndSaveCommand.RaiseCanExecuteChanged();
    }

    private static string FormatStats(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "0 mot • 0 caractère";
        }

        int charCount = text.Length;
        int wordCount = text.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Length;
        string wordLabel = wordCount <= 1 ? "mot" : "mots";
        string charLabel = charCount <= 1 ? "caractère" : "caractères";
        return $"{wordCount} {wordLabel} • {charCount} {charLabel}";
    }

    public void Dispose()
    {
        _elapsedTimer.Stop();
        _activeCts?.Cancel();
        _activeCts?.Dispose();
    }
}
