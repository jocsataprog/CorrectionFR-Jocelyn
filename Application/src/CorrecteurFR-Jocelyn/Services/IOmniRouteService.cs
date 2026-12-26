using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public interface IOmniRouteService
{
    Task<OmniRouteStatus> TestConnectionAsync(
        string serverUrl,
        string? apiKey,
        CancellationToken cancellationToken = default);

    Task<OmniRouteComboFetchResult> GetCombosAsync(
        string serverUrl,
        string? apiKey,
        CancellationToken cancellationToken = default);

    Task<CorrectionResult> ProcessTextAsync(
        string text,
        CorrectionMode mode,
        string comboId,
        AppSettings settings,
        string? apiKey,
        CancellationToken cancellationToken = default,
        IReadOnlyList<LearningExample>? relevantExamples = null);
}
