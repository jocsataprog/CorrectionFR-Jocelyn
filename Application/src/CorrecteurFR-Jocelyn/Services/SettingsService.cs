using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string SettingsFilePath { get; }

    public SettingsService(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            SettingsFilePath = customFilePath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            SettingsFilePath = Path.Combine(appData, "CorrecteurFR-Jocelyn", "settings.json");
        }
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsFilePath))
            {
                return new AppSettings();
            }

            string json = File.ReadAllText(SettingsFilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            return Normalize(settings ?? new AppSettings());
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var normalized = Normalize(settings);
        string? directory = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(normalized, JsonOptions);
        File.WriteAllText(SettingsFilePath, json);
    }

    public static AppSettings Normalize(AppSettings settings)
    {
        var normalized = settings.Clone();

        normalized.FontSize = Math.Clamp(normalized.FontSize, 10.0, 28.0);
        normalized.TimeoutSeconds = Math.Clamp(normalized.TimeoutSeconds, 10, 600);

        normalized.OllamaServerUrl = string.IsNullOrWhiteSpace(normalized.OllamaServerUrl)
            ? AppSettings.DefaultServerUrl
            : normalized.OllamaServerUrl.Trim().TrimEnd('/');

        if (!Uri.TryCreate(normalized.OllamaServerUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            normalized.OllamaServerUrl = AppSettings.DefaultServerUrl;
        }

        normalized.ModelName = string.IsNullOrWhiteSpace(normalized.ModelName)
            ? AppSettings.DefaultModelName
            : normalized.ModelName.Trim();

        // Normalisation additive OmniRoute
        normalized.OmniRouteTimeoutSeconds = Math.Clamp(normalized.OmniRouteTimeoutSeconds, 10, 600);
        normalized.OmniRouteRefreshIntervalSeconds = Math.Clamp(normalized.OmniRouteRefreshIntervalSeconds, 15, 3600);

        normalized.OmniRouteServerUrl = string.IsNullOrWhiteSpace(normalized.OmniRouteServerUrl)
            ? AppSettings.DefaultOmniRouteServerUrl
            : normalized.OmniRouteServerUrl.Trim().TrimEnd('/');

        if (!Uri.TryCreate(normalized.OmniRouteServerUrl, UriKind.Absolute, out var omniUri) ||
            (omniUri.Scheme != Uri.UriSchemeHttp && omniUri.Scheme != Uri.UriSchemeHttps))
        {
            normalized.OmniRouteServerUrl = AppSettings.DefaultOmniRouteServerUrl;
        }

        normalized.SelectedOmniRouteComboId = string.IsNullOrWhiteSpace(normalized.SelectedOmniRouteComboId)
            ? null
            : normalized.SelectedOmniRouteComboId.Trim();

        normalized.SelectedOmniRouteComboDisplayName = string.IsNullOrWhiteSpace(normalized.SelectedOmniRouteComboDisplayName)
            ? normalized.SelectedOmniRouteComboId
            : normalized.SelectedOmniRouteComboDisplayName.Trim();

        return normalized;
    }
}
