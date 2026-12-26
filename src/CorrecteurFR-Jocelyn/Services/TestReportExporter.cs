using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public static class TestReportExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static void ExportJson(TestRunReport report, string filePath)
    {
        EnsureDirectory(filePath);
        string json = JsonSerializer.Serialize(report, JsonOptions);
        File.WriteAllText(filePath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static void ExportCsv(TestRunReport report, string filePath)
    {
        EnsureDirectory(filePath);
        var sb = new StringBuilder();

        // Résumé général
        sb.AppendLine("SECTION;METRIQUE;VALEUR");
        sb.AppendLine($"Résumé;Identifiant;{Escape(report.RunId)}");
        sb.AppendLine($"Résumé;Date;{Escape(report.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))}");
        sb.AppendLine($"Résumé;Modèle;{Escape(report.ModelName)}");
        sb.AppendLine($"Résumé;Version/Digest;{Escape(report.ModelVersionOrDigest)}");
        sb.AppendLine($"Résumé;Mode testé;{Escape(report.ModeFilter)}");
        sb.AppendLine($"Résumé;Total tests;{report.Summary.TotalCount}");
        sb.AppendLine($"Résumé;Exécutés;{report.Summary.ExecutedCount}");
        sb.AppendLine($"Résumé;Réussis;{report.Summary.PassedCount}");
        sb.AppendLine($"Résumé;Échoués;{report.Summary.FailedCount}");
        sb.AppendLine($"Résumé;À vérifier;{report.Summary.ManualReviewCount}");
        sb.AppendLine($"Résumé;Non exécutés;{report.Summary.NotExecutedCount}");
        sb.AppendLine($"Résumé;Taux de réussite (%);{report.Summary.SuccessRatePercent.ToString("F1", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Résumé;Durée totale (ms);{report.Summary.TotalDurationMs.ToString("F1", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Résumé;Temps moyen (ms);{report.Summary.AverageResponseMs.ToString("F1", CultureInfo.InvariantCulture)}");
        sb.AppendLine();

        // Par catégorie
        sb.AppendLine("CATÉGORIE;TOTAL;RÉUSSIS;ÉCHOUÉS;À VÉRIFIER;TAUX (%)");
        foreach (var cat in report.ByCategory)
        {
            sb.AppendLine(
                $"{Escape(cat.Category)};{cat.Total};{cat.Passed};{cat.Failed};{cat.ManualReview};{cat.SuccessRatePercent.ToString("F1", CultureInfo.InvariantCulture)}");
        }
        sb.AppendLine();

        // Par mode
        sb.AppendLine("MODE;TOTAL;RÉUSSIS;ÉCHOUÉS;À VÉRIFIER;TEMPS MOYEN (ms);TAUX (%)");
        foreach (var mode in report.ByMode)
        {
            sb.AppendLine(
                $"{Escape(mode.Mode)};{mode.Total};{mode.Passed};{mode.Failed};{mode.ManualReview};{mode.AverageDurationMs.ToString("F1", CultureInfo.InvariantCulture)};{mode.SuccessRatePercent.ToString("F1", CultureInfo.InvariantCulture)}");
        }
        sb.AppendLine();

        // Détail de tous les cas
        sb.AppendLine("ID;CATÉGORIE;MODE;DIFFICULTÉ;STATUT;TEMPS (ms);RAISON;ENTRÉE;ATTENDU;OBTENU");
        foreach (var r in report.Results)
        {
            sb.AppendLine(string.Join(';',
                Escape(r.Id),
                Escape(r.Category),
                Escape(r.ModeLabel),
                Escape(r.Difficulty),
                Escape(r.StatusLabel),
                r.DurationMs.ToString("F1", CultureInfo.InvariantCulture),
                Escape(r.Reason),
                Escape(r.Input),
                Escape(r.ExpectedOutput),
                Escape(r.ActualOutput)));
        }

        // UTF-8 avec BOM pour ouverture propre dans Excel français
        File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        string cleaned = value.Replace("\r\n", " ↵ ").Replace("\n", " ↵ ").Replace("\r", " ↵ ");
        return $"\"{cleaned.Replace("\"", "\"\"")}\"";
    }

    private static void EnsureDirectory(string filePath)
    {
        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}
