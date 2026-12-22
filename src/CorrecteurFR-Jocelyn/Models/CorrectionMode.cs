namespace CorrecteurFRJocelyn.Models;

public enum CorrectionMode
{
    Corriger,
    Reformuler,
    Professionnel
}

public static class CorrectionModeExtensions
{
    public static string ToDisplayName(this CorrectionMode mode) => mode switch
    {
        CorrectionMode.Corriger => "Corriger",
        CorrectionMode.Reformuler => "Reformuler",
        CorrectionMode.Professionnel => "Professionnel",
        _ => "Corriger"
    };
}
