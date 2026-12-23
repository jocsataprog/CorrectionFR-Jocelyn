using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public sealed class OllamaService : IOllamaService, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    public OllamaService(HttpClient? httpClient = null)
    {
        if (httpClient is not null)
        {
            _httpClient = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            _httpClient = new HttpClient
            {
                // Le délai réel est géré par CancellationTokenSource pour permettre un réglage dynamique.
                Timeout = Timeout.InfiniteTimeSpan
            };
            _ownsHttpClient = true;
        }
    }

    public async Task<OllamaStatus> CheckAvailabilityAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        string baseUrl = NormalizeBaseUrl(settings.OllamaServerUrl);
        string targetModel = settings.ModelName.Trim();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

        try
        {
            using var response = await _httpClient.GetAsync($"{baseUrl}/api/tags", timeoutCts.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return OllamaStatus.Unavailable;
            }

            var tags = await response.Content.ReadFromJsonAsync<OllamaTagsResponse>(JsonOptions, timeoutCts.Token).ConfigureAwait(false);
            if (tags?.Models is null || !ContainsModel(tags.Models, targetModel))
            {
                return OllamaStatus.ModelNotFound;
            }

            return OllamaStatus.Ready(targetModel);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return OllamaStatus.Unavailable;
        }
        catch (HttpRequestException)
        {
            return OllamaStatus.Unavailable;
        }
        catch (JsonException)
        {
            return new OllamaStatus(
                OllamaConnectionState.Erreur,
                "La réponse du serveur Ollama est invalide.");
        }
    }

    public async Task<CorrectionResult> ProcessTextAsync(
        string text,
        CorrectionMode mode,
        AppSettings settings,
        CancellationToken cancellationToken = default,
        IReadOnlyList<LearningExample>? relevantExamples = null)
    {
        var trace = await ProcessTextWithTraceAsync(text, mode, settings, cancellationToken, relevantExamples)
            .ConfigureAwait(false);
        return new CorrectionResult(trace.FinalText, trace.Elapsed);
    }

    public async Task<CorrectionTraceResult> ProcessTextWithTraceAsync(
        string text,
        CorrectionMode mode,
        AppSettings settings,
        CancellationToken cancellationToken = default,
        IReadOnlyList<LearningExample>? relevantExamples = null)
    {
        string baseUrl = NormalizeBaseUrl(settings.OllamaServerUrl);
        string targetModel = settings.ModelName.Trim();

        var messages = PromptBuilder.BuildMessages(text, mode, relevantExamples);
        string systemPromptSent = messages.FirstOrDefault(m => m.Role == "system")?.Content ?? string.Empty;

        var requestPayload = new OllamaChatRequest
        {
            Model = targetModel,
            Messages = messages,
            Stream = false,
            Think = false,
            KeepAlive = "10m",
            Options = PromptBuilder.BuildOptions(text, mode)
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.TimeoutSeconds, 10, 600)));

        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                $"{baseUrl}/api/chat",
                requestPayload,
                JsonOptions,
                timeoutCts.Token).ConfigureAwait(false);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException("Le modèle CorrecteurFR-Jocelyn est introuvable.");
            }

            if (!response.IsSuccessStatusCode)
            {
                string errorDetail = await TryReadOllamaErrorAsync(response, timeoutCts.Token).ConfigureAwait(false);
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(errorDetail)
                        ? $"Erreur du serveur Ollama (code {(int)response.StatusCode})."
                        : $"Erreur Ollama : {errorDetail}");
            }

            var chatResponse = await response.Content
                .ReadFromJsonAsync<OllamaChatResponse>(JsonOptions, timeoutCts.Token)
                .ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(chatResponse?.Error))
            {
                if (chatResponse.Error.Contains("not found", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Le modèle CorrecteurFR-Jocelyn est introuvable.");
                }

                throw new InvalidOperationException($"Erreur Ollama : {chatResponse.Error}");
            }

            string rawContent = chatResponse?.Message?.Content ?? string.Empty;
            string sanitized = ResponseSanitizer.Sanitize(rawContent, text);
            stopwatch.Stop();

            return new CorrectionTraceResult(systemPromptSent, rawContent, sanitized, sanitized, stopwatch.Elapsed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException(
                $"Le délai d'attente maximal ({settings.TimeoutSeconds} s) a été dépassé.");
        }
        catch (HttpRequestException)
        {
            throw new InvalidOperationException(
                "Ollama n'est pas disponible.\nVeuillez démarrer Ollama.");
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                "Impossible de lire la réponse renvoyée par Ollama.");
        }
    }

    private static bool ContainsModel(IEnumerable<OllamaModelTag> models, string targetModel)
    {
        foreach (var model in models)
        {
            string? name = model.Name ?? model.Model;
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            if (string.Equals(name, targetModel, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Gérer la correspondance sans tag explicite si :latest est implicite
            if (!targetModel.Contains(':') &&
                string.Equals(name, $"{targetModel}:latest", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<string> TryReadOllamaErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var err = await response.Content.ReadFromJsonAsync<OllamaChatResponse>(JsonOptions, cancellationToken).ConfigureAwait(false);
            return err?.Error ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string NormalizeBaseUrl(string url) =>
        string.IsNullOrWhiteSpace(url)
            ? AppSettings.DefaultServerUrl
            : url.Trim().TrimEnd('/');

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }
}
