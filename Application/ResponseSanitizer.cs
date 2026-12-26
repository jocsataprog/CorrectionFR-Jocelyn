using System.Text.RegularExpressions;

namespace CorrecteurFRJocelyn.Services;

public static partial class ResponseSanitizer
{
    [GeneratedRegex(@"<think>[\s\S]*?</think>", RegexOptions.IgnoreCase)]
    private static partial Regex ThinkBlockRegex();

    [GeneratedRegex(@"<think>[\s\S]*$", RegexOptions.IgnoreCase)]
    private static partial Regex UnclosedThinkBlockRegex();

    [GeneratedRegex(@"<\|(?:im_start|im_end|endoftext|start|end|assistant|user|system)\|>")]
    private static partial Regex SpecialTokenRegex();

    [GeneratedRegex(@"<tool_call>[\s\S]*?</tool_call>", RegexOptions.IgnoreCase)]
    private static partial Regex ToolCallRegex();

    [GeneratedRegex(@"^\s*```(?:text|markdown|md|fr)?\r?\n([\s\S]*?)\r?\n```\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex WrappingCodeFenceRegex();

    [GeneratedRegex(@"^(?:Correction|Texte corrigé|Texte reformulé|Version professionnelle|Réponse)\s*:\s*\r?\n?", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingLabelRegex();

    /// <summary>
    /// Nettoie la réponse du modèle pour retirer toute trace de raisonnement interne
    /// ou balise technique tout en conservant les retours à la ligne du texte.
    /// </summary>
    public static string Sanitize(string? rawResponse, string? originalText = null)
    {
        if (string.IsNullOrEmpty(rawResponse))
        {
            return string.Empty;
        }

        string cleaned = rawResponse;

        cleaned = ThinkBlockRegex().Replace(cleaned, string.Empty);
        cleaned = UnclosedThinkBlockRegex().Replace(cleaned, string.Empty);
        cleaned = ToolCallRegex().Replace(cleaned, string.Empty);
        cleaned = SpecialTokenRegex().Replace(cleaned, string.Empty);

        // Si le modèle a entouré toute sa réponse de backticks markdown
        var fenceMatch = WrappingCodeFenceRegex().Match(cleaned);
        if (fenceMatch.Success)
        {
            cleaned = fenceMatch.Groups[1].Value;
        }

        // Retirer un éventuel préfixe parasite ("Correction :") uniquement s'il n'était pas dans l'original
        var labelMatch = LeadingLabelRegex().Match(cleaned);
        if (labelMatch.Success &&
            (string.IsNullOrEmpty(originalText) || !LeadingLabelRegex().IsMatch(originalText)))
        {
            cleaned = cleaned[labelMatch.Length..];
        }

        // Normaliser les fins de ligne pour WPF (\r\n)
        cleaned = cleaned.Replace("\r\n", "\n").Replace("\r", "\n");

        // Retirer les espaces superflus en fin de ligne ajoutés parfois par les modèles LLM (ex. saut de ligne Markdown "  \n")
        cleaned = TrailingLineSpacesRegex().Replace(cleaned, "\n");

        // Ne supprimer que les sauts de ligne/espaces en début et fin globale du bloc
        cleaned = cleaned.Trim();

        return cleaned.Replace("\n", Environment.NewLine);
    }

    [GeneratedRegex(@"[ \t]+\n")]
    private static partial Regex TrailingLineSpacesRegex();
}
