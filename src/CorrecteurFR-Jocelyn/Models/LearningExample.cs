namespace CorrecteurFRJocelyn.Models;

public sealed class LearningExample
{
    public long Id { get; set; }
    public CorrectionMode Mode { get; set; }
    public string OriginalText { get; set; } = string.Empty;
    public string ValidatedText { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;
    public int UsageCount { get; set; }

    public string ModeLabel => Mode.ToDisplayName();

    public string OriginalPreview => BuildPreview(OriginalText, 90);
    public string ValidatedPreview => BuildPreview(ValidatedText, 90);

    public string UsageLabel => UsageCount switch
    {
        0 => "Jamais réutilisé",
        1 => "Réutilisé 1 fois",
        _ => $"Réutilisé {UsageCount} fois"
    };

    private static string BuildPreview(string text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string singleLine = text.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Trim();
        return singleLine.Length <= maxLength ? singleLine : singleLine[..maxLength] + "…";
    }
}
