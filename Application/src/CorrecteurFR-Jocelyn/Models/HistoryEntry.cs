namespace CorrecteurFRJocelyn.Models;

public sealed class HistoryEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public CorrectionMode Mode { get; set; }
    public string OriginalText { get; set; } = string.Empty;
    public string CorrectedText { get; set; } = string.Empty;
    public double DurationSeconds { get; set; }

    public string Preview => OriginalText.Length <= 80
        ? OriginalText.Replace("\r", " ").Replace("\n", " ")
        : OriginalText[..80].Replace("\r", " ").Replace("\n", " ") + "…";
}
