using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public sealed class TestHistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ReportsDirectory { get; }

    public TestHistoryService(string? customDirectory = null)
    {
        if (!string.IsNullOrWhiteSpace(customDirectory))
        {
            ReportsDirectory = customDirectory;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            ReportsDirectory = Path.Combine(appData, "CorrecteurFR-Jocelyn", "test_reports");
        }
    }

    public string SaveReport(TestRunReport report)
    {
        Directory.CreateDirectory(ReportsDirectory);
        string fileName = $"run_{report.Timestamp:yyyyMMdd_HHmmss}_{report.RunId}.json";
        string path = Path.Combine(ReportsDirectory, fileName);
        File.WriteAllText(path, JsonSerializer.Serialize(report, JsonOptions));
        return path;
    }

    public List<TestRunReport> LoadAll()
    {
        if (!Directory.Exists(ReportsDirectory))
        {
            return [];
        }

        var reports = new List<TestRunReport>();
        foreach (string file in Directory.GetFiles(ReportsDirectory, "*.json"))
        {
            try
            {
                string json = File.ReadAllText(file);
                var report = JsonSerializer.Deserialize<TestRunReport>(json, JsonOptions);
                if (report is not null)
                {
                    reports.Add(report);
                }
            }
            catch
            {
                // Ignorer les fichiers corrompus
            }
        }

        return reports.OrderByDescending(r => r.Timestamp).ToList();
    }

    public static TestRunComparison CompareRuns(TestRunReport baseline, TestRunReport current)
    {
        var comparison = new TestRunComparison
        {
            BaselineRunId = baseline.RunId,
            CurrentRunId = current.RunId,
            BaselineDate = baseline.Timestamp,
            CurrentDate = current.Timestamp
        };

        var baselineMap = baseline.Results
            .GroupBy(r => r.Id)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var curr in current.Results)
        {
            if (!baselineMap.TryGetValue(curr.Id, out var prev))
            {
                continue;
            }

            if (prev.Status == curr.Status)
            {
                comparison.UnchangedCount++;
                continue;
            }

            bool isImprovement =
                (prev.Status == TestOutcomeStatus.Echoue && curr.Status == TestOutcomeStatus.Reussi) ||
                (prev.Status == TestOutcomeStatus.AVerifier && curr.Status == TestOutcomeStatus.Reussi) ||
                (prev.Status == TestOutcomeStatus.Echoue && curr.Status == TestOutcomeStatus.AVerifier);

            bool isRegression =
                (prev.Status == TestOutcomeStatus.Reussi && curr.Status != TestOutcomeStatus.Reussi) ||
                (prev.Status == TestOutcomeStatus.AVerifier && curr.Status == TestOutcomeStatus.Echoue);

            var item = new TestComparisonItem
            {
                TestId = curr.Id,
                Category = curr.Category,
                PreviousStatus = prev.Status.ToDisplayName(),
                CurrentStatus = curr.Status.ToDisplayName(),
                ChangeType = isImprovement ? "Amélioration" : isRegression ? "Régression" : "Changement"
            };

            if (isImprovement)
            {
                comparison.Improvements.Add(item);
            }
            else if (isRegression)
            {
                comparison.Regressions.Add(item);
            }
        }

        return comparison;
    }
}
