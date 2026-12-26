namespace CorrecteurFRJocelyn.Models;

public enum OllamaConnectionState
{
    Verification,
    Pret,
    OllamaIndisponible,
    ModeleIntrouvable,
    Erreur
}

public sealed record OllamaStatus(OllamaConnectionState State, string Message)
{
    public static readonly OllamaStatus Checking = new(
        OllamaConnectionState.Verification,
        "Vérification d'Ollama...");

    public static OllamaStatus Ready(string modelName) => new(
        OllamaConnectionState.Pret,
        $"Ollama prêt ({modelName})");

    public static readonly OllamaStatus Unavailable = new(
        OllamaConnectionState.OllamaIndisponible,
        "Ollama n'est pas disponible.\nVeuillez démarrer Ollama.");

    public static readonly OllamaStatus ModelNotFound = new(
        OllamaConnectionState.ModeleIntrouvable,
        "Le modèle CorrecteurFR-Jocelyn est introuvable.");
}
