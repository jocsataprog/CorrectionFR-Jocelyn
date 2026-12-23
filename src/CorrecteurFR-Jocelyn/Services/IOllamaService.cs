using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public sealed record CorrectionResult(string Text, TimeSpan Elapsed);

public sealed record CorrectionTraceResult(
    string SystemPromptSent,
    string RawResponse,
    string SanitizedResponse,
    string FinalText,
    TimeSpan Elapsed);

public interface IOllamaService
{
    Task<OllamaStatus> CheckAvailabilityAsync(AppSettings settings, CancellationToken cancellationToken = default);

    Task<CorrectionResult> ProcessTextAsync(
        string text,
        CorrectionMode mode,
        AppSettings settings,
        CancellationToken cancellationToken = default,
        IReadOnlyList<LearningExample>? relevantExamples = null);

    Task<CorrectionTraceResult> ProcessTextWithTraceAsync(
        string text,
        CorrectionMode mode,
        AppSettings settings,
        CancellationToken cancellationToken = default,
        IReadOnlyList<LearningExample>? relevantExamples = null);
}
