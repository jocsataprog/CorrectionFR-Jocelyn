using System.Text.RegularExpressions;

namespace CorrecteurFRJocelyn.Services;

public sealed record SensitiveEntityIssue(string Entity, string Reason);

public sealed record SensitiveEntityReport(IReadOnlyList<SensitiveEntityIssue> Issues)
{
    public bool HasIssues => Issues.Count > 0;
    public string Summary => HasIssues
        ? string.Join(" ; ", Issues.Select(i => $"« {i.Entity} » ({i.Reason})"))
        : string.Empty;
}

/// <summary>
/// Vérifie de manière déterministe (indépendamment du modèle IA) que les informations
/// sensibles du texte original (références, montants, dates, téléphones, pourcentages,
/// noms propres/sociétés en milieu de phrase) n'ont pas été altérées ni supprimées.
/// Ne modifie jamais le texte automatiquement.
/// </summary>
public static partial class SensitiveEntityGuard
{
    // Codes/références (ex. F-2026-42, F-900, DEV-884, FR76-0001, CNT-2026, #99412)
    [GeneratedRegex(@"(?:#[A-Za-z0-9\-]+|\b[A-Z][A-Z0-9]*-(?=[A-Z0-9\-]*\d)[A-Z0-9\-]+\b)")]
    private static partial Regex ReferenceCodeRegex();

    // Téléphones français (ex. 06 12 34 56 78, +33 6 12 34 56 78)
    [GeneratedRegex(@"(?:\+33|0)\s*[1-9](?:[\s.\-]?\d{2}){4}\b")]
    private static partial Regex FrenchPhoneRegex();

    // Dates numériques (ex. 05/09/2026)
    [GeneratedRegex(@"\b\d{1,2}/\d{1,2}/\d{2,4}\b")]
    private static partial Regex NumericDateRegex();

    // Montants / pourcentages (ex. 1 250,50 €, 480 €, 15 %)
    [GeneratedRegex(@"\b\d{1,3}(?:[\s\u00A0\u202F]\d{3})*(?:[.,]\d+)?\s*(?:€|%|EUR)")]
    private static partial Regex AmountOrPercentRegex();

    // Noms propres en milieu de phrase (mot débutant par une majuscule précédé d'un mot non suivi de fin de phrase)
    [GeneratedRegex(@"(?<=[\p{L}\p{N},;:]\s+)\b([A-ZÉÈÊÀÂÎÏÔÙÛÇ][a-zA-ZéèêëàâäîïôöùûüçÉÈÊÀÂÎÏÔÙÛÇ]{2,})\b")]
    private static partial Regex MidSentenceCapitalizedRegex();

    private static readonly HashSet<string> NonProperNounWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "Bonjour", "Bonsoir", "Madame", "Monsieur", "Mademoiselle", "Merci", "Cordialement",
        "Veuillez", "Attention", "Par", "Dans", "Pour", "Avec", "Sans", "Sous", "Sur",
        "Nous", "Vous", "Ils", "Elles", "Cette", "Cet", "Ces", "Les", "Des", "Une",
        "Janvier", "Février", "Mars", "Avril", "Mai", "Juin", "Juillet", "Août",
        "Septembre", "Octobre", "Novembre", "Décembre",
        "Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi", "Dimanche"
    };

    public static SensitiveEntityReport Inspect(string? originalText, string? outputText)
    {
        if (string.IsNullOrWhiteSpace(originalText) || string.IsNullOrWhiteSpace(outputText))
        {
            return new SensitiveEntityReport([]);
        }

        string normOriginal = NormalizeSpaces(originalText);
        string normOutput = NormalizeSpaces(outputText);

        var entities = new HashSet<string>(StringComparer.Ordinal);
        var issues = new List<SensitiveEntityIssue>();

        CollectMatches(ReferenceCodeRegex(), normOriginal, entities);
        CollectMatches(FrenchPhoneRegex(), normOriginal, entities);
        CollectMatches(NumericDateRegex(), normOriginal, entities);
        CollectMatches(AmountOrPercentRegex(), normOriginal, entities);

        foreach (Match m in MidSentenceCapitalizedRegex().Matches(normOriginal))
        {
            string word = m.Groups[1].Value;
            if (!NonProperNounWords.Contains(word))
            {
                entities.Add(word);
            }
        }

        foreach (string entity in entities)
        {
            if (normOutput.Contains(entity, StringComparison.Ordinal))
            {
                continue;
            }

            // Vérifier si l'entité est présente avec un trait d'union parasite (ex. Jocelyn -> Joc-elyn)
            if (ContainsHyphenatedCorruption(normOutput, entity))
            {
                issues.Add(new SensitiveEntityIssue(entity, "altéré par un trait d'union parasite"));
            }
            else if (normOutput.Contains(entity, StringComparison.OrdinalIgnoreCase))
            {
                // Simple différence de casse sur un mot en majuscule : tolérée uniquement pour les mots simples
                if (!ReferenceCodeRegex().IsMatch(entity))
                {
                    continue;
                }
                issues.Add(new SensitiveEntityIssue(entity, "casse modifiée"));
            }
            else
            {
                issues.Add(new SensitiveEntityIssue(entity, "supprimé ou modifié"));
            }
        }

        return new SensitiveEntityReport(issues);
    }

    private static bool ContainsHyphenatedCorruption(string output, string entity)
    {
        if (entity.Length < 4 || entity.Contains('-'))
        {
            return false;
        }

        string strippedOutput = output.Replace("-", string.Empty);
        return strippedOutput.Contains(entity, StringComparison.OrdinalIgnoreCase) &&
               !output.Contains(entity, StringComparison.OrdinalIgnoreCase);
    }

    private static void CollectMatches(Regex regex, string text, HashSet<string> target)
    {
        foreach (Match match in regex.Matches(text))
        {
            string value = match.Value.Trim();
            if (!string.IsNullOrEmpty(value))
            {
                target.Add(value);
            }
        }
    }

    private static string NormalizeSpaces(string text) =>
        text.Replace('\u00A0', ' ').Replace('\u202F', ' ');
}
