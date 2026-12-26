using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

/// <summary>
/// Connecteur HTTP indépendant pour OmniRoute (API locale réelle :
/// GET /api/monitoring/health, GET /v1/combos, POST /v1/chat/completions).
/// Ne modifie jamais la configuration ni les stratégies de routage d'OmniRoute.
/// </summary>
public sealed class OmniRouteService : IOmniRouteService, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    public OmniRouteService(HttpClient? httpClient = null)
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

    public async Task<OmniRouteStatus> TestConnectionAsync(
        string serverUrl,
        string? apiKey,
        CancellationToken cancellationToken = default)
    {
        string baseUrl = NormalizeBaseUrl(serverUrl);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(8));

        try
        {
            using var healthReq = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/api/monitoring/health");
            ApplyAuthHeader(healthReq, apiKey);

            using var healthResp = await _httpClient.SendAsync(healthReq, timeoutCts.Token).ConfigureAwait(false);
            if (healthResp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return OmniRouteStatus.AuthRejected;
            }

            if (!healthResp.IsSuccessStatusCode)
            {
                return new OmniRouteStatus(
                    OmniRouteConnectionState.Erreur,
                    $"OmniRoute a répondu avec le code HTTP {(int)healthResp.StatusCode}.");
            }

            var combosResult = await GetCombosAsync(baseUrl, apiKey, timeoutCts.Token).ConfigureAwait(false);
            if (!combosResult.Success)
            {
                return new OmniRouteStatus(
                    combosResult.State,
                    combosResult.ErrorMessage ?? "Impossible de récupérer les Combos OmniRoute.");
            }

            return OmniRouteStatus.Ready(combosResult.Combos.Count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new OmniRouteStatus(
                OmniRouteConnectionState.Indisponible,
                "Délai d'attente dépassé lors du test de connexion à OmniRoute.");
        }
        catch (HttpRequestException)
        {
            return OmniRouteStatus.Unavailable;
        }
        catch (Exception)
        {
            return new OmniRouteStatus(
                OmniRouteConnectionState.Erreur,
                "Erreur lors de la vérification du serveur OmniRoute.");
        }
    }

    public async Task<OmniRouteComboFetchResult> GetCombosAsync(
        string serverUrl,
        string? apiKey,
        CancellationToken cancellationToken = default)
    {
        string baseUrl = NormalizeBaseUrl(serverUrl);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            using var response = await SendGetCombosAsync($"{baseUrl}/v1/combos", apiKey, timeoutCts.Token)
                .ConfigureAwait(false);

            // Repli sur /api/v1/combos uniquement si /v1/combos renvoie 404 (selon la configuration du préfixe).
            HttpResponseMessage activeResponse = response;
            HttpResponseMessage? fallbackResponse = null;

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                fallbackResponse = await SendGetCombosAsync($"{baseUrl}/api/v1/combos", apiKey, timeoutCts.Token)
                    .ConfigureAwait(false);
                activeResponse = fallbackResponse;
            }

            using (fallbackResponse)
            {
                if (activeResponse.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    return new OmniRouteComboFetchResult(
                        false,
                        [],
                        "Authentification refusée par OmniRoute. Vérifiez votre clé API.",
                        OmniRouteConnectionState.AuthRefusee);
                }

                if (!activeResponse.IsSuccessStatusCode)
                {
                    return new OmniRouteComboFetchResult(
                        false,
                        [],
                        $"Impossible de récupérer les Combos OmniRoute (code {(int)activeResponse.StatusCode}).",
                        OmniRouteConnectionState.Erreur);
                }

                var payload = await activeResponse.Content
                    .ReadFromJsonAsync<OmniRouteCombosResponse>(JsonOptions, timeoutCts.Token)
                    .ConfigureAwait(false);

                var dtos = payload?.Data ?? payload?.Combos ?? [];
                var combos = new List<OmniRouteComboItem>(dtos.Count);
                var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var dto in dtos)
                {
                    if (dto.IsHidden == true)
                    {
                        continue;
                    }

                    string? name = dto.Name?.Trim();
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        continue;
                    }

                    // Dans OmniRoute 3.8.55, /v1/chat/completions route le Combo par son nom exact ("model": "<name>").
                    if (!seenIds.Add(name))
                    {
                        continue;
                    }

                    combos.Add(new OmniRouteComboItem(
                        Id: name,
                        DisplayName: name,
                        Strategy: string.IsNullOrWhiteSpace(dto.Strategy) ? null : dto.Strategy.Trim(),
                        Description: string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
                        ModelCount: dto.Models?.Count ?? 0));
                }

                return new OmniRouteComboFetchResult(
                    true,
                    combos,
                    null,
                    OmniRouteConnectionState.Pret);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new OmniRouteComboFetchResult(
                false,
                [],
                "Délai dépassé lors de la récupération des Combos OmniRoute.",
                OmniRouteConnectionState.Indisponible);
        }
        catch (HttpRequestException)
        {
            return new OmniRouteComboFetchResult(
                false,
                [],
                "OmniRoute est inaccessible. Vérifiez qu'il est démarré et que le port est correct.",
                OmniRouteConnectionState.Indisponible);
        }
        catch (JsonException)
        {
            return new OmniRouteComboFetchResult(
                false,
                [],
                "La liste des Combos renvoyée par OmniRoute est invalide.",
                OmniRouteConnectionState.Erreur);
        }
    }

    public async Task<CorrectionResult> ProcessTextAsync(
        string text,
        CorrectionMode mode,
        string comboId,
        AppSettings settings,
        string? apiKey,
        CancellationToken cancellationToken = default,
        IReadOnlyList<LearningExample>? relevantExamples = null)
    {
        if (string.IsNullOrWhiteSpace(comboId))
        {
            throw new InvalidOperationException("Veuillez sélectionner un Combo OmniRoute avant de lancer le traitement.");
        }

        string baseUrl = NormalizeBaseUrl(settings.OmniRouteServerUrl);
        int timeoutSeconds = Math.Clamp(settings.OmniRouteTimeoutSeconds, 10, 600);

        // Réutilisation stricte de PromptBuilder sans modifier les prompts existants.
        var messages = PromptBuilder.BuildMessages(text, mode, relevantExamples)
            .Select(m => new OmniRouteChatMessageDto
            {
                Role = m.Role,
                Content = m.Content
            })
            .ToList();

        var requestPayload = new OmniRouteChatRequest
        {
            Model = comboId.Trim(),
            Messages = messages,
            Stream = false
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/v1/chat/completions")
            {
                Content = JsonContent.Create(requestPayload, options: JsonOptions)
            };
            ApplyAuthHeader(request, apiKey);

            using var response = await _httpClient.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                throw new InvalidOperationException(
                    "Authentification refusée par OmniRoute. Vérifiez votre clé API dans la configuration OmniRoute.");
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException(
                    $"Le Combo « {comboId} » est introuvable ou n'est plus disponible dans OmniRoute.");
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new InvalidOperationException(
                    "Quota épuisé ou limite de requêtes atteinte sur les fournisseurs du Combo OmniRoute.");
            }

            if (!response.IsSuccessStatusCode)
            {
                string detail = await TryReadErrorMessageAsync(response, apiKey, timeoutCts.Token).ConfigureAwait(false);
                if (IsQuotaMessage(detail))
                {
                    throw new InvalidOperationException(
                        "Quota épuisé ou limite atteinte sur les fournisseurs du Combo OmniRoute.");
                }

                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(detail)
                        ? $"Erreur du serveur OmniRoute (code {(int)response.StatusCode})."
                        : $"Erreur OmniRoute : {detail}");
            }

            var chatResponse = await response.Content
                .ReadFromJsonAsync<OmniRouteChatResponse>(JsonOptions, timeoutCts.Token)
                .ConfigureAwait(false);

            string? rawContent = chatResponse?.Choices?.FirstOrDefault()?.Message?.Content;
            if (string.IsNullOrWhiteSpace(rawContent))
            {
                throw new InvalidOperationException("OmniRoute a renvoyé une réponse vide.");
            }

            // Réutilisation de la logique de nettoyage existante.
            string sanitized = ResponseSanitizer.Sanitize(rawContent, text);
            if (string.IsNullOrWhiteSpace(sanitized))
            {
                throw new InvalidOperationException("OmniRoute a renvoyé une réponse vide.");
            }

            stopwatch.Stop();
            return new CorrectionResult(sanitized, stopwatch.Elapsed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException(
                $"Le délai d'attente maximal ({timeoutSeconds} s) a été dépassé avec OmniRoute.");
        }
        catch (HttpRequestException)
        {
            throw new InvalidOperationException(
                "OmniRoute est inaccessible. Vérifiez qu'il est démarré et que l'adresse/le port sont corrects.");
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                "Impossible de lire la réponse renvoyée par OmniRoute.");
        }
    }

    private Task<HttpResponseMessage> SendGetCombosAsync(
        string url,
        string? apiKey,
        CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        ApplyAuthHeader(request, apiKey);
        return _httpClient.SendAsync(request, cancellationToken);
    }

    private static void ApplyAuthHeader(HttpRequestMessage request, string? apiKey)
    {
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        }
    }

    private static async Task<string> TryReadErrorMessageAsync(
        HttpResponseMessage response,
        string? apiKey,
        CancellationToken cancellationToken)
    {
        try
        {
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(body))
            {
                return string.Empty;
            }

            string extracted = string.Empty;
            try
            {
                var envelope = JsonSerializer.Deserialize<OmniRouteErrorEnvelope>(body, JsonOptions);
                if (envelope?.Error is JsonElement err)
                {
                    if (err.ValueKind == JsonValueKind.String)
                    {
                        extracted = err.GetString() ?? string.Empty;
                    }
                    else if (err.ValueKind == JsonValueKind.Object &&
                             err.TryGetProperty("message", out var msgProp) &&
                             msgProp.ValueKind == JsonValueKind.String)
                    {
                        extracted = msgProp.GetString() ?? string.Empty;
                    }
                }

                if (string.IsNullOrWhiteSpace(extracted) && !string.IsNullOrWhiteSpace(envelope?.Message))
                {
                    extracted = envelope.Message;
                }
            }
            catch (JsonException)
            {
                extracted = body.Length > 220 ? body[..220] : body;
            }

            return SecureCredentialService.Redact(extracted.Trim(), apiKey);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool IsQuotaMessage(string message) =>
        message.Contains("quota", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("rate limit", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("insufficient", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("credit", StringComparison.OrdinalIgnoreCase);

    public static string NormalizeBaseUrl(string? url) =>
        string.IsNullOrWhiteSpace(url)
            ? AppSettings.DefaultOmniRouteServerUrl
            : url.Trim().TrimEnd('/');

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }
}
