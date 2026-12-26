using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.Services;

namespace CorrecteurFRJocelyn.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    private AppTheme _theme;
    private double _fontSize;
    private string _ollamaServerUrl;
    private string _modelName;
    private bool _historyEnabled;
    private int _timeoutSeconds;
    private CorrectionMode _defaultMode;
    private string? _validationError;

    public SettingsViewModel(AppSettings currentSettings)
    {
        _theme = currentSettings.Theme;
        _fontSize = currentSettings.FontSize;
        _ollamaServerUrl = currentSettings.OllamaServerUrl;
        _modelName = currentSettings.ModelName;
        _historyEnabled = currentSettings.HistoryEnabled;
        _timeoutSeconds = currentSettings.TimeoutSeconds;
        _defaultMode = currentSettings.DefaultMode;

        ResetDefaultsCommand = new RelayCommand(ResetDefaults);
    }

    public Array Themes { get; } = Enum.GetValues<AppTheme>();
    public Array CorrectionModes { get; } = Enum.GetValues<CorrectionMode>();

    public AppTheme Theme
    {
        get => _theme;
        set => SetProperty(ref _theme, value);
    }

    public double FontSize
    {
        get => _fontSize;
        set => SetProperty(ref _fontSize, Math.Round(value, 0));
    }

    public string OllamaServerUrl
    {
        get => _ollamaServerUrl;
        set
        {
            if (SetProperty(ref _ollamaServerUrl, value))
            {
                ValidationError = null;
            }
        }
    }

    public string ModelName
    {
        get => _modelName;
        set
        {
            if (SetProperty(ref _modelName, value))
            {
                ValidationError = null;
            }
        }
    }

    public bool HistoryEnabled
    {
        get => _historyEnabled;
        set => SetProperty(ref _historyEnabled, value);
    }

    public int TimeoutSeconds
    {
        get => _timeoutSeconds;
        set => SetProperty(ref _timeoutSeconds, value);
    }

    public CorrectionMode DefaultMode
    {
        get => _defaultMode;
        set => SetProperty(ref _defaultMode, value);
    }

    public string? ValidationError
    {
        get => _validationError;
        private set
        {
            if (SetProperty(ref _validationError, value))
            {
                OnPropertyChanged(nameof(HasValidationError));
            }
        }
    }

    public bool HasValidationError => !string.IsNullOrEmpty(_validationError);

    public RelayCommand ResetDefaultsCommand { get; }

    public AppSettings? BuildValidatedSettings()
    {
        if (!Uri.TryCreate(OllamaServerUrl?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            ValidationError = "Veuillez saisir une adresse HTTP/HTTPS valide (ex. http://127.0.0.1:11434).";
            return null;
        }

        if (string.IsNullOrWhiteSpace(ModelName))
        {
            ValidationError = "Veuillez saisir un nom de modèle Ollama valide.";
            return null;
        }

        return SettingsService.Normalize(new AppSettings
        {
            Theme = Theme,
            FontSize = FontSize,
            OllamaServerUrl = OllamaServerUrl.Trim().TrimEnd('/'),
            ModelName = ModelName.Trim(),
            HistoryEnabled = HistoryEnabled,
            TimeoutSeconds = TimeoutSeconds,
            DefaultMode = DefaultMode
        });
    }

    private void ResetDefaults()
    {
        Theme = AppTheme.Clair;
        FontSize = AppSettings.DefaultFontSize;
        OllamaServerUrl = AppSettings.DefaultServerUrl;
        ModelName = AppSettings.DefaultModelName;
        HistoryEnabled = false;
        TimeoutSeconds = AppSettings.DefaultTimeoutSeconds;
        DefaultMode = CorrectionMode.Corriger;
        ValidationError = null;
    }
}
