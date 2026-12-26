namespace CorrecteurFRJocelyn.Models;

public enum TestOutcomeStatus
{
    NonExecute,
    Reussi,
    Echoue,
    AVerifier
}

public static class TestOutcomeStatusExtensions
{
    public static string ToDisplayName(this TestOutcomeStatus status) => status switch
    {
        TestOutcomeStatus.Reussi => "Réussi",
        TestOutcomeStatus.Echoue => "Échoué",
        TestOutcomeStatus.AVerifier => "À vérifier manuellement",
        _ => "Non exécuté"
    };
}

public sealed class TestCase
{
    public string Id { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public CorrectionMode Mode { get; set; } = CorrectionMode.Corriger;
    public string Input { get; set; } = string.Empty;
    public string ExpectedOutput { get; set; } = string.Empty;
    public List<string> AcceptableOutputs { get; set; } = [];
    public List<string> RequiredTokens { get; set; } = [];
    public List<string> ForbiddenTerms { get; set; } = [];
    public string Criteria { get; set; } = string.Empty;
    public string Difficulty { get; set; } = "Moyen";
    public bool Validated { get; set; } = true;
}

public sealed class TestCaseResult
{
    public string Id { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public CorrectionMode Mode { get; set; }
    public string Difficulty { get; set; } = "Moyen";
    public string Input { get; set; } = string.Empty;
    public string ExpectedOutput { get; set; } = string.Empty;
    public string ActualOutput { get; set; } = string.Empty;
    public TestOutcomeStatus Status { get; set; } = TestOutcomeStatus.NonExecute;
    public string Reason { get; set; } = string.Empty;
    public double DurationMs { get; set; }

    // Données de diagnostic technique (réservées exclusivement aux campagnes de test)
    public string SystemPromptSent { get; set; } = string.Empty;
    public string RawOllamaResponse { get; set; } = string.Empty;
    public string SanitizedResponse { get; set; } = string.Empty;
    public bool UsedSqliteExamples { get; set; }
    public int SqliteExamplesCount { get; set; }
    public List<string> DetectedAnomalies { get; set; } = [];
    public string DiagnosticSummary { get; set; } = string.Empty;

    public string ModeLabel => Mode.ToDisplayName();
    public string StatusLabel => Status.ToDisplayName();
    public string DurationLabel => DurationMs > 0 ? $"{DurationMs / 1000.0:F2} s" : "—";
}

public sealed class CategoryStats
{
    public string Category { get; set; } = string.Empty;
    public int Total { get; set; }
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int ManualReview { get; set; }
    public double SuccessRatePercent { get; set; }
}

public sealed class ModeStats
{
    public string Mode { get; set; } = string.Empty;
    public int Total { get; set; }
    public int Passed { get; set; }
    public int Failed { get; set; }
    public int ManualReview { get; set; }
    public double AverageDurationMs { get; set; }
    public double SuccessRatePercent { get; set; }
}

public sealed class TestRunSummary
{
    public int TotalCount { get; set; }
    public int ExecutedCount { get; set; }
    public int PassedCount { get; set; }
    public int FailedCount { get; set; }
    public int ManualReviewCount { get; set; }
    public int NotExecutedCount { get; set; }
    public double SuccessRatePercent { get; set; }
    public double TotalDurationMs { get; set; }
    public double AverageResponseMs { get; set; }
}

public sealed class TestRunReport
{
    public string RunId { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public string ModelName { get; set; } = AppSettings.DefaultModelName;
    public string ModelVersionOrDigest { get; set; } = "local";
    public string ModeFilter { get; set; } = "Tous";
    public TestRunSummary Summary { get; set; } = new();
    public List<CategoryStats> ByCategory { get; set; } = [];
    public List<ModeStats> ByMode { get; set; } = [];
    public List<TestCaseResult> Results { get; set; } = [];

    public string DisplayLabel =>
        $"{Timestamp:dd/MM/yyyy HH:mm} — {ModeFilter} ({Summary.PassedCount}/{Summary.ExecutedCount} réussis, {Summary.SuccessRatePercent:F1} %)";
}

public sealed class TestComparisonItem
{
    public string TestId { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string PreviousStatus { get; set; } = string.Empty;
    public string CurrentStatus { get; set; } = string.Empty;
    public string ChangeType { get; set; } = string.Empty;
}

public sealed class TestRunComparison
{
    public string BaselineRunId { get; set; } = string.Empty;
    public string CurrentRunId { get; set; } = string.Empty;
    public DateTimeOffset BaselineDate { get; set; }
    public DateTimeOffset CurrentDate { get; set; }
    public List<TestComparisonItem> Improvements { get; set; } = [];
    public List<TestComparisonItem> Regressions { get; set; } = [];
    public int UnchangedCount { get; set; }
}
