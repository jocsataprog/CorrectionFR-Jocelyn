using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.Services;

namespace CorrecteurFRJocelyn.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly IOmniRouteService? _omniRouteService;
    private readonly SecureCredentialService? _credentialService;

    private AppTheme _theme;
    private double _fontSize;
    private string _ollamaServerUrl;
    private string _modelName;
    private bool _historyEnabled;
    private int _timeoutSeconds;
    private CorrectionMode _defaultMode;
    private AiEngineType _selectedEngine;
    private string _omniRouteServerHost;
    private string _omniRoutePort;
    private int _omniRouteTimeoutSeconds;
    private int _omniRouteRefreshIntervalSeconds;
    private string? _selectedOmniRouteComboId;
    private string? _selectedOmniRouteComboDisplayName;
    private string _pendingApiKey = string.Empty;
    private bool _clearStoredApiKey;
    private bool _hasStoredApiKey;
    private string? _omniRouteTestMessage;
    private bool _omniRouteTestIsError;
    private bool _isTestingOmniRoute;
    private string? _validationError;

    public SettingsViewModel(
        AppSettings currentSettings,
        IOmniRouteService? omniRouteService = null,
        SecureCredentialService? credentialService = null)
    {
        _omniRouteService = omniRouteService;
        _credentialService = credentialService;

        _theme = currentSettings.Theme;
        _fontSize = currentSettings.FontSize;
        _ollamaServerUrl = currentSettings.OllamaServerUrl;
        _modelName = currentSettings.ModelName;
        _historyEnabled = currentSettings.HistoryEnabled;
        _timeoutSeconds = currentSettings.TimeoutSeconds;
        _defaultMode = currentSettings.DefaultMode;
        _selectedEngine = currentSettings.SelectedEngine;
        _omniRouteTimeoutSeconds = currentSettings.OmniRouteTimeoutSeconds;
        _omniRouteRefreshIntervalSeconds = currentSettings.OmniRouteRefreshIntervalSeconds;
        _selectedOmniRouteComboId = currentSettings.SelectedOmniRouteComboId;
        _selectedOmniRouteComboDisplayName = currentSettings.SelectedOmniRouteComboDisplayName;

        (string host, string port) = SplitUrlAndPort(currentSettings.OmniRouteServerUrl);
        _omniRouteServerHost = host;
        _omniRoutePort = port;
        _hasStoredApiKey = _credentialService?.HasApiKey() ?? false;

        ResetDefaultsCommand = new RelayCommand(ResetDefaults);
        TestOmniRouteCommand = new AsyncRelayCommand(TestOmniRouteConnectionAsync, () => !_isTestingOmniRoute && _omniRouteService is not null);
        RefreshOmniRouteCombosCommand = new AsyncRelayCommand(RefreshOmniRouteCombosAsync, () => !_isTestingOmniRoute && _omniRouteService is not null);
        ClearApiKeyCommand = new RelayCommand(MarkApiKeyForRemoval, () => HasStoredApiKey && !_clearStoredApiKey);
    }

    public Array Themes { get; } = Enum.GetValues<AppTheme>();
    public Array CorrectionModes { get; } = Enum.GetValues<CorrectionMode>();
    public Array AiEngines { get; } = Enum.GetValues<AiEngineType>();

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

    public string OmniRouteServerHost
    {
        get => _omniRouteServerHost;
        set
        {
            if (SetProperty(ref _omniRouteServerHost, value))
            {
                ValidationError = null;
                OmniRouteTestMessage = null;
            }
        }
    }

    public string OmniRoutePort
    {
        get => _omniRoutePort;
        set
        {
            if (SetProperty(ref _omniRoutePort, value))
            {
                ValidationError = null;
                OmniRouteTestMessage = null;
            }
        }
    }

    public int OmniRouteTimeoutSeconds
    {
        get => _omniRouteTimeoutSeconds;
        set => SetProperty(ref _omniRouteTimeoutSeconds, value);
    }

    public int OmniRouteRefreshIntervalSeconds
    {
        get => _omniRouteRefreshIntervalSeconds;
        set => SetProperty(ref _omniRouteRefreshIntervalSeconds, value);
    }

    public bool HasStoredApiKey
    {
        get => _hasStoredApiKey;
        private set
        {
            if (SetProperty(ref _hasStoredApiKey, value))
            {
                OnPropertyChanged(nameof(ApiKeyStatusText));
                ClearApiKeyCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string ApiKeyStatusText =>
        _clearStoredApiKey
            ? "La clé enregistrée sera supprimée à l'enregistrement."
            : HasStoredApiKey
                ? "Une clé API est enregistrée de façon sécurisée (Windows DPAPI). Laissez vide pour la conserver."
                : "Aucune clé API enregistrée (optionnelle si OmniRoute autorise l'accès local sans clé).";

    public string? OmniRouteTestMessage
    {
        get => _omniRouteTestMessage;
        private set
        {
            if (SetProperty(ref _omniRouteTestMessage, value))
            {
                OnPropertyChanged(nameof(HasOmniRouteTestMessage));
            }
        }
    }

    public bool HasOmniRouteTestMessage => !string.IsNullOrWhiteSpace(_omniRouteTestMessage);

    public bool OmniRouteTestIsError
    {
        get => _omniRouteTestIsError;
        private set => SetProperty(ref _omniRouteTestIsError, value);
    }

    public bool IsTestingOmniRoute
    {
        get => _isTestingOmniRoute;
        private set
        {
            if (SetProperty(ref _isTestingOmniRoute, value))
            {
                TestOmniRouteCommand.RaiseCanExecuteChanged();
                RefreshOmniRouteCombosCommand.RaiseCanExecuteChanged();
            }
        }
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
    public AsyncRelayCommand TestOmniRouteCommand { get; }
    public AsyncRelayCommand RefreshOmniRouteCombosCommand { get; }
    public RelayCommand ClearApiKeyCommand { get; }

    public void SetPendingApiKey(string? newApiKey)
    {
        _pendingApiKey = newApiKey?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(_pendingApiKey))
        {
            _clearStoredApiKey = false;
            OnPropertyChanged(nameof(ApiKeyStatusText));
            ClearApiKeyCommand.RaiseCanExecuteChanged();
        }
    }

    public AppSettings? BuildValidatedSettings()
    {
        if (!Uri.TryCreate(OllamaServerUrl?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            ValidationError = "Veuillez saisir une adresse Ollama HTTP/HTTPS valide (ex. http://127.0.0.1:11434).";
            return null;
        }

        if (string.IsNullOrWhiteSpace(ModelName))
        {
            ValidationError = "Veuillez saisir un nom de modèle Ollama valide.";
            return null;
        }

        if (!TryBuildOmniRouteUrl(out string omniRouteUrl, out string? omniError))
        {
            ValidationError = omniError;
            return null;
        }

        // Sauvegarde sécurisée DPAPI uniquement si l'utilisateur a modifié ou effacé la clé.
        if (_credentialService is not null)
        {
            if (_clearStoredApiKey)
            {
                _credentialService.DeleteApiKey();
            }
            else if (!string.IsNullOrEmpty(_pendingApiKey))
            {
                _credentialService.SaveApiKey(_pendingApiKey);
            }
        }

        return SettingsService.Normalize(new AppSettings
        {
            Theme = Theme,
            FontSize = FontSize,
            OllamaServerUrl = OllamaServerUrl.Trim().TrimEnd('/'),
            ModelName = ModelName.Trim(),
            HistoryEnabled = HistoryEnabled,
            TimeoutSeconds = TimeoutSeconds,
            DefaultMode = DefaultMode,
            SelectedEngine = _selectedEngine,
            OmniRouteServerUrl = omniRouteUrl,
            OmniRouteTimeoutSeconds = OmniRouteTimeoutSeconds,
            OmniRouteRefreshIntervalSeconds = OmniRouteRefreshIntervalSeconds,
            SelectedOmniRouteComboId = _selectedOmniRouteComboId,
            SelectedOmniRouteComboDisplayName = _selectedOmniRouteComboDisplayName
        });
    }

    private async Task TestOmniRouteConnectionAsync()
    {
        if (_omniRouteService is null)
        {
            return;
        }

        if (!TryBuildOmniRouteUrl(out string url, out string? error))
        {
            OmniRouteTestIsError = true;
            OmniRouteTestMessage = error;
            return;
        }

        IsTestingOmniRoute = true;
        OmniRouteTestIsError = false;
        OmniRouteTestMessage = "Test de connexion à OmniRoute en cours...";

        try
        {
            string? effectiveKey = GetEffectiveApiKey();
            var status = await _omniRouteService.TestConnectionAsync(url, effectiveKey);
            OmniRouteTestIsError = status.State != OmniRouteConnectionState.Pret;
            OmniRouteTestMessage = SecureCredentialService.Redact(status.Message, effectiveKey);
        }
        finally
        {
            IsTestingOmniRoute = false;
        }
    }

    private async Task RefreshOmniRouteCombosAsync()
    {
        if (_omniRouteService is null)
        {
            return;
        }

        if (!TryBuildOmniRouteUrl(out string url, out string? error))
        {
            OmniRouteTestIsError = true;
            OmniRouteTestMessage = error;
            return;
        }

        IsTestingOmniRoute = true;
        OmniRouteTestIsError = false;
        OmniRouteTestMessage = "Récupération des Combos OmniRoute...";

        try
        {
            string? effectiveKey = GetEffectiveApiKey();
            var result = await _omniRouteService.GetCombosAsync(url, effectiveKey);
            if (result.Success)
            {
                OmniRouteTestIsError = false;
                OmniRouteTestMessage = result.Combos.Count == 0
                    ? "Connexion réussie, mais aucun Combo n'est configuré dans OmniRoute."
                    : $"Liste des Combos actualisée ({result.Combos.Count} disponible{(result.Combos.Count > 1 ? "s" : "")}).";
            }
            else
            {
                OmniRouteTestIsError = true;
                OmniRouteTestMessage = SecureCredentialService.Redact(
                    result.ErrorMessage ?? "Impossible de récupérer les Combos OmniRoute.",
                    effectiveKey);
            }
        }
        finally
        {
            IsTestingOmniRoute = false;
        }
    }

    private string? GetEffectiveApiKey()
    {
        if (_clearStoredApiKey)
        {
            return null;
        }

        if (!string.IsNullOrEmpty(_pendingApiKey))
        {
            return _pendingApiKey;
        }

        return _credentialService?.LoadApiKey();
    }

    private void MarkApiKeyForRemoval()
    {
        _clearStoredApiKey = true;
        _pendingApiKey = string.Empty;
        OnPropertyChanged(nameof(ApiKeyStatusText));
        ClearApiKeyCommand.RaiseCanExecuteChanged();
    }

    private bool TryBuildOmniRouteUrl(out string combinedUrl, out string? error)
    {
        combinedUrl = string.Empty;
        error = null;

        string rawHost = OmniRouteServerHost?.Trim().TrimEnd('/') ?? string.Empty;
        if (!Uri.TryCreate(rawHost, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            error = "Veuillez saisir une URL OmniRoute HTTP/HTTPS valide (ex. http://127.0.0.1).";
            return false;
        }

        string portText = OmniRoutePort?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(portText))
        {
            if (!int.TryParse(portText, out int port) || port < 1 || port > 65535)
            {
                error = "Le port OmniRoute doit être compris entre 1 et 65535.";
                return false;
            }

            var builder = new UriBuilder(uri) { Port = port };
            combinedUrl = builder.Uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
            return true;
        }

        combinedUrl = uri.GetLeftPart(UriPartial.Authority).TrimEnd('/');
        return true;
    }

    private static (string Host, string Port) SplitUrlAndPort(string? serverUrl)
    {
        if (!Uri.TryCreate(serverUrl, UriKind.Absolute, out var uri))
        {
            return ("http://127.0.0.1", AppSettings.DefaultOmniRoutePort.ToString());
        }

        string hostWithoutPort = $"{uri.Scheme}://{uri.Host}";
        string port = uri.IsDefaultPort ? string.Empty : uri.Port.ToString();
        return (hostWithoutPort, port);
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
        OmniRouteServerHost = "http://127.0.0.1";
        OmniRoutePort = AppSettings.DefaultOmniRoutePort.ToString();
        OmniRouteTimeoutSeconds = AppSettings.DefaultOmniRouteTimeoutSeconds;
        OmniRouteRefreshIntervalSeconds = AppSettings.DefaultOmniRouteRefreshIntervalSeconds;
        OmniRouteTestMessage = null;
        ValidationError = null;
    }
}
