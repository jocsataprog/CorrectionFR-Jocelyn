using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public sealed class HistoryService
{
    private const int MaxEntries = 100;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string HistoryFilePath { get; }

    public HistoryService(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            HistoryFilePath = customFilePath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            HistoryFilePath = Path.Combine(appData, "CorrecteurFR-Jocelyn", "history.json");
        }
    }

    public List<HistoryEntry> Load()
    {
        try
        {
            if (!File.Exists(HistoryFilePath))
            {
                return [];
            }

            string json = File.ReadAllText(HistoryFilePath);
            return JsonSerializer.Deserialize<List<HistoryEntry>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void Add(HistoryEntry entry, bool historyEnabled)
    {
        // Confidentialité : ne rien enregistrer si l'historique est désactivé.
        if (!historyEnabled)
        {
            return;
        }

        var entries = Load();
        entries.Insert(0, entry);
        if (entries.Count > MaxEntries)
        {
            entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);
        }

        Save(entries);
    }

    public void Delete(Guid id)
    {
        var entries = Load();
        int removed = entries.RemoveAll(e => e.Id == id);
        if (removed > 0)
        {
            Save(entries);
        }
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(HistoryFilePath))
            {
                File.Delete(HistoryFilePath);
            }
        }
        catch
        {
            // Ignorer les erreurs d'E/S lors de la purge.
        }
    }

    private void Save(List<HistoryEntry> entries)
    {
        string? directory = Path.GetDirectoryName(HistoryFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(entries, JsonOptions);
        File.WriteAllText(HistoryFilePath, json);
    }
}
