using System.Text.RegularExpressions;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public sealed record DiagnosticReport(
    List<string> DetectedAnomalies,
    string Summary);

/// <summary>
/// Analyse factuelle et déterministe des étapes de traitement d'un cas de test.
/// N'attribue jamais une cause sans preuve technique et sépare les anomalies
/// détectables automatiquement des points nécessitant une vérification humaine.
/// </summary>
public static partial class DiagnosticAnalyzer
{
    [GeneratedRegex(@"\b(?:j'ai|je)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FirstPersonSingularRegex();

    [GeneratedRegex(@"\b(?:nous avons|nous)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FirstPersonPluralRegex();

    public static DiagnosticReport Analyze(
        TestCase testCase,
        TestCaseResult result,
        string systemPromptSent,
        string rawResponse,
        string sanitizedResponse,
        string finalText,
        bool usedSqliteExamples)
    {
        var anomalies = new List<string>();

        // 1. Vérifier les transformations entre étapes du pipeline
        bool promptOverridden = !string.IsNullOrEmpty(systemPromptSent);
        if (promptOverridden)
        {
            anomalies.Add($"[Pipeline] Prompt système personnalisé transmis ({systemPromptSent.Length} car.) — le prompt natif du Modelfile a été remplacé pour cet appel.");
        }
        else
        {
            anomalies.Add("[Pipeline] Aucun prompt système de surcharge transmis — prompt natif du Modelfile utilisé.");
        }

        if (usedSqliteExamples)
        {
            anomalies.Add($"[Pipeline] Exemples SQLite injectés pour ce test ({result.SqliteExamplesCount}).");
        }

        string normRaw = Normalize(rawResponse);
        string normSanitized = Normalize(sanitizedResponse);
        string normFinal = Normalize(finalText);
        string normInput = Normalize(testCase.Input);
        string normExpected = Normalize(testCase.ExpectedOutput);

        if (!string.Equals(normRaw, normSanitized, StringComparison.Ordinal))
        {
            anomalies.Add("[Étape Sanitizer] ResponseSanitizer a modifié la réponse brute d'Ollama (suppression de balises, préfixe ou espaces de fin de ligne).");
        }
        else
        {
            anomalies.Add("[Étape Sanitizer] Aucune modification introduite par ResponseSanitizer.");
        }

        if (!string.Equals(normSanitized, normFinal, StringComparison.Ordinal))
        {
            anomalies.Add("[Étape Affichage] Écart détecté entre la réponse nettoyée et le résultat final affiché.");
        }

        // 2. Anomalies sur le contenu (par rapport à l'entrée et à l'attendu)
        var entityReport = SensitiveEntityGuard.Inspect(testCase.Input, finalText);
        if (entityReport.HasIssues)
        {
            foreach (var issue in entityReport.Issues)
            {
                anomalies.Add($"[Entité sensible] « {issue.Entity} » : {issue.Reason}.");
            }
        }

        if (testCase.Mode == CorrectionMode.Corriger)
        {
            // Pronoms modifiés
            bool inJe = FirstPersonSingularRegex().IsMatch(normInput);
            bool inNous = FirstPersonPluralRegex().IsMatch(normInput);
            bool outJe = FirstPersonSingularRegex().IsMatch(normFinal);
            bool outNous = FirstPersonPluralRegex().IsMatch(normFinal);
            if ((inJe && !outJe && outNous && !inNous) || (inNous && !outNous && outJe && !inJe))
            {
                anomalies.Add("[Pronom] Changement de personne grammaticale détecté entre l'entrée et la sortie.");
            }

            // Différence avec l'attendu (mots supprimés / ajoutés / modifiés)
            if (result.Status != TestOutcomeStatus.Reussi)
            {
                var diffExpected = DiffService.Compare(normExpected, normFinal);
                if (diffExpected.Summary.RemovedCount > 0)
                {
                    anomalies.Add($"[Suppression] {diffExpected.Summary.RemovedCount} mot(s)/jeton(s) présent(s) dans l'attendu absent(s) de la réponse.");
                }
                if (diffExpected.Summary.AddedCount > 0)
                {
                    anomalies.Add($"[Ajout] {diffExpected.Summary.AddedCount} mot(s)/jeton(s) supplémentaire(s) par rapport à l'attendu.");
                }
                if (diffExpected.Summary.ModifiedCount > 0)
                {
                    anomalies.Add($"[Écart lexical/accord] {diffExpected.Summary.ModifiedCount} jeton(s) différent(s) — vérification grammaticale humaine recommandée si la variante peut être valide.");
                }
            }

            // Reformulation inutile sur phrase déjà correcte
            if (string.Equals(testCase.Category, "Phrases déjà correctes", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(normInput, normFinal, StringComparison.Ordinal))
            {
                anomalies.Add("[Reformulation inutile] Une phrase déjà correcte a été modifiée par le modèle.");
            }
        }
        else if (result.Status == TestOutcomeStatus.AVerifier)
        {
            anomalies.Add("[Vérification humaine] Les contraintes automatiques sont respectées ; la qualité stylistique et la fidélité sémantique complète nécessitent une relecture humaine.");
        }

        // 3. Résumé factuel sans spéculation
        string summary;
        if (result.Status == TestOutcomeStatus.Reussi)
        {
            summary = "Test réussi. Aucune anomalie détectée entre le texte attendu et la réponse finale.";
        }
        else if (!string.Equals(normRaw, normSanitized, StringComparison.Ordinal) &&
                 string.Equals(normRaw, normExpected, StringComparison.Ordinal))
        {
            summary = "Preuve technique : la réponse brute correspondait à l'attendu ; ResponseSanitizer a introduit l'écart.";
        }
        else if (string.Equals(normRaw, normSanitized, StringComparison.Ordinal) &&
                 string.Equals(normSanitized, normFinal, StringComparison.Ordinal))
        {
            summary = "Preuve technique : l'écart était déjà présent dans la réponse brute d'Ollama (aucune modification par ResponseSanitizer ni par l'interface).";
        }
        else
        {
            summary = "Écart détecté à analyser manuellement à l'aide des étapes ci-dessous.";
        }

        return new DiagnosticReport(anomalies, summary);
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value
            .Replace("\r\n", "\n")
            .Replace("\r", "\n")
            .Replace('\u00A0', ' ')
            .Replace('\u202F', ' ')
            .Trim();
    }
}
