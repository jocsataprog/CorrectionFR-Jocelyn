namespace CorrecteurFRJocelyn.Models;

public enum AppTheme
{
    Clair,
    Sombre
}

public sealed class AppSettings
{
    public const string DefaultServerUrl = "http://127.0.0.1:11434";
    public const string DefaultModelName = "correcteurfr-jocelyn:latest";
    public const double DefaultFontSize = 14.0;
    public const int DefaultTimeoutSeconds = 120;

    public const string DefaultOmniRouteServerUrl = "http://127.0.0.1:20128";
    public const int DefaultOmniRoutePort = 20128;
    public const int DefaultOmniRouteTimeoutSeconds = 120;
    public const int DefaultOmniRouteRefreshIntervalSeconds = 60;

    public AppTheme Theme { get; set; } = AppTheme.Clair;
    public double FontSize { get; set; } = DefaultFontSize;
    public string OllamaServerUrl { get; set; } = DefaultServerUrl;
    public string ModelName { get; set; } = DefaultModelName;
    public bool HistoryEnabled { get; set; } = false;
    public int TimeoutSeconds { get; set; } = DefaultTimeoutSeconds;
    public CorrectionMode DefaultMode { get; set; } = CorrectionMode.Corriger;

    // Paramètres additifs OmniRoute (aucune clé API ici : stockée via DPAPI)
    public AiEngineType SelectedEngine { get; set; } = AiEngineType.Ollama;
    public string OmniRouteServerUrl { get; set; } = DefaultOmniRouteServerUrl;
    public int OmniRouteTimeoutSeconds { get; set; } = DefaultOmniRouteTimeoutSeconds;
    public int OmniRouteRefreshIntervalSeconds { get; set; } = DefaultOmniRouteRefreshIntervalSeconds;
    public string? SelectedOmniRouteComboId { get; set; }
    public string? SelectedOmniRouteComboDisplayName { get; set; }

    public AppSettings Clone() => new()
    {
        Theme = Theme,
        FontSize = FontSize,
        OllamaServerUrl = OllamaServerUrl,
        ModelName = ModelName,
        HistoryEnabled = HistoryEnabled,
        TimeoutSeconds = TimeoutSeconds,
        DefaultMode = DefaultMode,
        SelectedEngine = SelectedEngine,
        OmniRouteServerUrl = OmniRouteServerUrl,
        OmniRouteTimeoutSeconds = OmniRouteTimeoutSeconds,
        OmniRouteRefreshIntervalSeconds = OmniRouteRefreshIntervalSeconds,
        SelectedOmniRouteComboId = SelectedOmniRouteComboId,
        SelectedOmniRouteComboDisplayName = SelectedOmniRouteComboDisplayName
    };
}
