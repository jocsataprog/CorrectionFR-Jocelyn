using System.Windows;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Views;

public partial class TestDiagnosticWindow : Window
{
    public TestDiagnosticWindow(TestCaseResult result)
    {
        InitializeComponent();

        TitleTextBlock.Text = $"Diagnostic — {result.Id}";
        string sqliteInfo = result.UsedSqliteExamples
            ? $"Exemples SQLite : {result.SqliteExamplesCount}"
            : "Exemples SQLite : aucun (base de test isolée)";
        SubtitleTextBlock.Text = $"{result.Category} • Mode {result.ModeLabel} • {result.DurationLabel} • {sqliteInfo}";
        StatusBadgeTextBlock.Text = result.StatusLabel;

        SummaryTextBlock.Text = string.IsNullOrWhiteSpace(result.DiagnosticSummary)
            ? result.Reason
            : result.DiagnosticSummary;

        AnomaliesList.ItemsSource = result.DetectedAnomalies.Count > 0
            ? result.DetectedAnomalies
            : new[] { "Aucune trace de diagnostic enregistrée pour ce rapport antérieur. Relancez la campagne pour capturer toutes les étapes." };

        OriginalTextBox.Text = result.Input;
        SystemPromptTextBox.Text = string.IsNullOrEmpty(result.SystemPromptSent)
            ? "(aucun prompt système de surcharge — prompt natif du Modelfile utilisé)"
            : result.SystemPromptSent;
        RawResponseTextBox.Text = string.IsNullOrEmpty(result.RawOllamaResponse)
            ? "(non disponible pour un rapport antérieur)"
            : result.RawOllamaResponse;
        SanitizedTextBox.Text = string.IsNullOrEmpty(result.SanitizedResponse)
            ? "(non disponible pour un rapport antérieur)"
            : result.SanitizedResponse;
        FinalTextBox.Text = result.ActualOutput;
        ExpectedTextBox.Text = result.ExpectedOutput;
    }
}
