namespace CorrecteurFRJocelyn.Models;

public enum AiEngineType
{
    Ollama,
    OmniRoute
}

public static class AiEngineTypeExtensions
{
    public static string ToDisplayName(this AiEngineType engine) => engine switch
    {
        AiEngineType.Ollama => "Ollama (Local)",
        AiEngineType.OmniRoute => "OmniRoute (Local)",
        _ => engine.ToString()
    };
}
