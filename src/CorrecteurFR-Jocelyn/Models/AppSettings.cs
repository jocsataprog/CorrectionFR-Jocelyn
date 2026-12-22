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

    public AppTheme Theme { get; set; } = AppTheme.Clair;
    public double FontSize { get; set; } = DefaultFontSize;
    public string OllamaServerUrl { get; set; } = DefaultServerUrl;
    public string ModelName { get; set; } = DefaultModelName;
    public bool HistoryEnabled { get; set; } = false;
    public int TimeoutSeconds { get; set; } = DefaultTimeoutSeconds;
    public CorrectionMode DefaultMode { get; set; } = CorrectionMode.Corriger;

    public AppSettings Clone() => new()
    {
        Theme = Theme,
        FontSize = FontSize,
        OllamaServerUrl = OllamaServerUrl,
        ModelName = ModelName,
        HistoryEnabled = HistoryEnabled,
        TimeoutSeconds = TimeoutSeconds,
        DefaultMode = DefaultMode
    };
}
