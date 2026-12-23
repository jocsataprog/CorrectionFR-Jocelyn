using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public static class TestCaseRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static List<TestCase> LoadAll(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath) && File.Exists(customFilePath))
        {
            string json = File.ReadAllText(customFilePath);
            return JsonSerializer.Deserialize<List<TestCase>>(json, JsonOptions) ?? [];
        }

        // Chargement depuis la ressource WPF embarquée (fonctionne en dev, Release et EXE packagé)
        try
        {
            var packUri = new Uri("pack://application:,,,/CorrecteurFR-Jocelyn;component/Assets/test_cases.json", UriKind.Absolute);
            var info = Application.GetResourceStream(packUri);
            if (info is not null)
            {
                using var reader = new StreamReader(info.Stream);
                string json = reader.ReadToEnd();
                return JsonSerializer.Deserialize<List<TestCase>>(json, JsonOptions) ?? [];
            }
        }
        catch
        {
            // Fallback pour exécution hors contexte WPF Application (ex. lanceur de tests CLI)
        }

        string fallbackPath = Path.Combine(AppContext.BaseDirectory, "Assets", "test_cases.json");
        if (File.Exists(fallbackPath))
        {
            return JsonSerializer.Deserialize<List<TestCase>>(File.ReadAllText(fallbackPath), JsonOptions) ?? [];
        }

        // Dernier fallback vers le fichier source si exécuté depuis le dépôt
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "CorrecteurFR-Jocelyn", "Assets", "test_cases.json");
            if (File.Exists(candidate))
            {
                return JsonSerializer.Deserialize<List<TestCase>>(File.ReadAllText(candidate), JsonOptions) ?? [];
            }
            dir = dir.Parent;
        }

        return [];
    }
}
