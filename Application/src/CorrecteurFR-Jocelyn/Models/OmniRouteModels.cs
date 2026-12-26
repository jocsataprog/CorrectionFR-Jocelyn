using System.Text.Json.Serialization;

namespace CorrecteurFRJocelyn.Models;

public enum OmniRouteConnectionState
{
    Verification,
    Pret,
    Indisponible,
    AuthRefusee,
    Erreur
}

public sealed record OmniRouteStatus(OmniRouteConnectionState State, string Message)
{
    public static readonly OmniRouteStatus Checking = new(
        OmniRouteConnectionState.Verification,
        "Vérification d'OmniRoute...");

    public static OmniRouteStatus Ready(int comboCount) => new(
        OmniRouteConnectionState.Pret,
        comboCount switch
        {
            0 => "OmniRoute connecté (aucun Combo configuré)",
            1 => "OmniRoute connecté (1 Combo)",
            _ => $"OmniRoute connecté ({comboCount} Combos)"
        });

    public static readonly OmniRouteStatus Unavailable = new(
        OmniRouteConnectionState.Indisponible,
        "OmniRoute est inaccessible. Vérifiez qu'il est démarré et que l'adresse/le port sont corrects.");

    public static readonly OmniRouteStatus AuthRejected = new(
        OmniRouteConnectionState.AuthRefusee,
        "Authentification OmniRoute refusée. Vérifiez la clé API dans la configuration OmniRoute.");
}

public sealed record OmniRouteComboItem(
    string Id,
    string DisplayName,
    string? Strategy = null,
    string? Description = null,
    int ModelCount = 0)
{
    public override string ToString() => DisplayName;
}

public sealed record OmniRouteComboFetchResult(
    bool Success,
    IReadOnlyList<OmniRouteComboItem> Combos,
    string? ErrorMessage,
    OmniRouteConnectionState State);

// DTOs pour l'API locale réelle d'OmniRoute 3.8.55 (/api/monitoring/health, /v1/combos, /v1/chat/completions)
public sealed class OmniRouteHealthResponse
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("setupComplete")]
    public bool? SetupComplete { get; set; }
}

public sealed class OmniRouteCombosResponse
{
    [JsonPropertyName("object")]
    public string? Object { get; set; }

    [JsonPropertyName("data")]
    public List<OmniRouteComboDto>? Data { get; set; }

    [JsonPropertyName("combos")]
    public List<OmniRouteComboDto>? Combos { get; set; }
}

public sealed class OmniRouteComboDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("strategy")]
    public string? Strategy { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("isHidden")]
    public bool? IsHidden { get; set; }

    [JsonPropertyName("models")]
    public List<object>? Models { get; set; }
}

public sealed class OmniRouteChatRequest
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("messages")]
    public List<OmniRouteChatMessageDto> Messages { get; set; } = [];

    [JsonPropertyName("stream")]
    public bool Stream { get; set; }
}

public sealed class OmniRouteChatMessageDto
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}

public sealed class OmniRouteChatResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("choices")]
    public List<OmniRouteChatChoiceDto>? Choices { get; set; }
}

public sealed class OmniRouteChatChoiceDto
{
    [JsonPropertyName("index")]
    public int Index { get; set; }

    [JsonPropertyName("message")]
    public OmniRouteChatMessageDto? Message { get; set; }

    [JsonPropertyName("finish_reason")]
    public string? FinishReason { get; set; }
}

public sealed class OmniRouteErrorEnvelope
{
    [JsonPropertyName("error")]
    public System.Text.Json.JsonElement? Error { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}
