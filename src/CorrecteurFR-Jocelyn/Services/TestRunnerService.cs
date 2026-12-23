using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public sealed class TestRunnerService
{
    private readonly IOllamaService _ollamaService;

    public TestRunnerService(IOllamaService ollamaService)
    {
        _ollamaService = ollamaService;
    }

    /// <summary>
    /// Exécute les cas de test de manière séquentielle (1 requête à la fois pour préserver les ressources)
    /// sans jamais toucher à la base SQLite de production de l'utilisateur.
    /// </summary>
    public async Task<TestRunReport> RunAsync(
        IReadOnlyList<TestCase> testCases,
        AppSettings settings,
        string modeFilterLabel,
        IProgress<(int Completed, int Total, TestCaseResult LastResult)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var report = new TestRunReport
        {
            Timestamp = DateTimeOffset.Now,
            ModelName = settings.ModelName,
            ModelVersionOrDigest = await TryGetModelDigestAsync(settings, cancellationToken).ConfigureAwait(false),
            ModeFilter = modeFilterLabel
        };

        int completed = 0;
        foreach (var testCase in testCases)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                report.Results.Add(new TestCaseResult
                {
                    Id = testCase.Id,
                    Category = testCase.Category,
                    Mode = testCase.Mode,
                    Difficulty = testCase.Difficulty,
                    Input = testCase.Input,
                    ExpectedOutput = testCase.ExpectedOutput,
                    Status = TestOutcomeStatus.NonExecute,
                    Reason = "Campagne annulée avant l'exécution de ce test."
                });
                continue;
            }

            TestCaseResult evalResult;
            try
            {
                // Appel indépendant avec trace technique (sans injecter la base SQLite de production)
                var trace = await _ollamaService
                    .ProcessTextWithTraceAsync(testCase.Input, testCase.Mode, settings, cancellationToken, relevantExamples: null)
                    .ConfigureAwait(false);

                evalResult = TestEvaluator.Evaluate(testCase, trace.FinalText, trace.Elapsed.TotalMilliseconds);
                evalResult.SystemPromptSent = trace.SystemPromptSent;
                evalResult.RawOllamaResponse = trace.RawResponse;
                evalResult.SanitizedResponse = trace.SanitizedResponse;
                evalResult.UsedSqliteExamples = false;
                evalResult.SqliteExamplesCount = 0;

                var diag = DiagnosticAnalyzer.Analyze(
                    testCase,
                    evalResult,
                    trace.SystemPromptSent,
                    trace.RawResponse,
                    trace.SanitizedResponse,
                    trace.FinalText,
                    usedSqliteExamples: false);
                evalResult.DetectedAnomalies = diag.DetectedAnomalies;
                evalResult.DiagnosticSummary = diag.Summary;
            }
            catch (OperationCanceledException)
            {
                evalResult = new TestCaseResult
                {
                    Id = testCase.Id,
                    Category = testCase.Category,
                    Mode = testCase.Mode,
                    Difficulty = testCase.Difficulty,
                    Input = testCase.Input,
                    ExpectedOutput = testCase.ExpectedOutput,
                    Status = TestOutcomeStatus.NonExecute,
                    Reason = "Test annulé par l'utilisateur."
                };
            }
            catch (Exception ex)
            {
                evalResult = new TestCaseResult
                {
                    Id = testCase.Id,
                    Category = testCase.Category,
                    Mode = testCase.Mode,
                    Difficulty = testCase.Difficulty,
                    Input = testCase.Input,
                    ExpectedOutput = testCase.ExpectedOutput,
                    Status = TestOutcomeStatus.Echoue,
                    Reason = $"Erreur technique : {ex.Message.Replace("\n", " ")}"
                };
            }

            report.Results.Add(evalResult);
            completed++;
            progress?.Report((completed, testCases.Count, evalResult));
        }

        ComputeAggregates(report);
        return report;
    }

    public static void ComputeAggregates(TestRunReport report)
    {
        var results = report.Results;
        var executed = results.Where(r => r.Status != TestOutcomeStatus.NonExecute).ToList();
        int passed = results.Count(r => r.Status == TestOutcomeStatus.Reussi);
        int failed = results.Count(r => r.Status == TestOutcomeStatus.Echoue);
        int manual = results.Count(r => r.Status == TestOutcomeStatus.AVerifier);
        int notExec = results.Count(r => r.Status == TestOutcomeStatus.NonExecute);
        double totalMs = executed.Sum(r => r.DurationMs);

        report.Summary = new TestRunSummary
        {
            TotalCount = results.Count,
            ExecutedCount = executed.Count,
            PassedCount = passed,
            FailedCount = failed,
            ManualReviewCount = manual,
            NotExecutedCount = notExec,
            SuccessRatePercent = executed.Count > 0 ? Math.Round(100.0 * passed / executed.Count, 1) : 0,
            TotalDurationMs = Math.Round(totalMs, 1),
            AverageResponseMs = executed.Count > 0 ? Math.Round(totalMs / executed.Count, 1) : 0
        };

        report.ByCategory = results
            .GroupBy(r => r.Category)
            .Select(g =>
            {
                int catExec = g.Count(r => r.Status != TestOutcomeStatus.NonExecute);
                int catPass = g.Count(r => r.Status == TestOutcomeStatus.Reussi);
                return new CategoryStats
                {
                    Category = g.Key,
                    Total = g.Count(),
                    Passed = catPass,
                    Failed = g.Count(r => r.Status == TestOutcomeStatus.Echoue),
                    ManualReview = g.Count(r => r.Status == TestOutcomeStatus.AVerifier),
                    SuccessRatePercent = catExec > 0 ? Math.Round(100.0 * catPass / catExec, 1) : 0
                };
            })
            .OrderBy(c => c.Category)
            .ToList();

        report.ByMode = results
            .GroupBy(r => r.Mode)
            .Select(g =>
            {
                var modeExec = g.Where(r => r.Status != TestOutcomeStatus.NonExecute).ToList();
                int modePass = g.Count(r => r.Status == TestOutcomeStatus.Reussi);
                return new ModeStats
                {
                    Mode = g.Key.ToDisplayName(),
                    Total = g.Count(),
                    Passed = modePass,
                    Failed = g.Count(r => r.Status == TestOutcomeStatus.Echoue),
                    ManualReview = g.Count(r => r.Status == TestOutcomeStatus.AVerifier),
                    AverageDurationMs = modeExec.Count > 0 ? Math.Round(modeExec.Average(r => r.DurationMs), 1) : 0,
                    SuccessRatePercent = modeExec.Count > 0 ? Math.Round(100.0 * modePass / modeExec.Count, 1) : 0
                };
            })
            .ToList();
    }

    private static async Task<string> TryGetModelDigestAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            string url = settings.OllamaServerUrl.Trim().TrimEnd('/') + "/api/tags";
            var doc = await http.GetFromJsonAsync<TagsDigestResponse>(url, cancellationToken).ConfigureAwait(false);
            var match = doc?.Models?.FirstOrDefault(m =>
                string.Equals(m.Name, settings.ModelName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(m.Model, settings.ModelName, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(match?.Digest))
            {
                return match.Digest.Length > 12 ? match.Digest[..12] : match.Digest;
            }
        }
        catch
        {
            // Digest optionnel
        }

        return "local";
    }

    private sealed class TagsDigestResponse
    {
        [JsonPropertyName("models")]
        public List<TagDigestItem>? Models { get; set; }
    }

    private sealed class TagDigestItem
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("model")]
        public string? Model { get; set; }

        [JsonPropertyName("digest")]
        public string? Digest { get; set; }
    }
}
