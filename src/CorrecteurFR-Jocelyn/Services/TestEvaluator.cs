using System.Text.RegularExpressions;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public static partial class TestEvaluator
{
    [GeneratedRegex(@"\[[^\]\r\n]{2,40}\]")]
    private static partial Regex PlaceholderBracketRegex();

    [GeneratedRegex(@"\b(?:j'ai|je)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FirstPersonSingularRegex();

    [GeneratedRegex(@"\b(?:nous avons|nous)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FirstPersonPluralRegex();

    public static TestCaseResult Evaluate(TestCase testCase, string actualOutput, double durationMs)
    {
        var result = new TestCaseResult
        {
            Id = testCase.Id,
            Category = testCase.Category,
            Mode = testCase.Mode,
            Difficulty = testCase.Difficulty,
            Input = testCase.Input,
            ExpectedOutput = testCase.ExpectedOutput,
            ActualOutput = actualOutput ?? string.Empty,
            DurationMs = durationMs
        };

        string normActual = Normalize(actualOutput);
        string normExpected = Normalize(testCase.ExpectedOutput);
        string normInput = Normalize(testCase.Input);

        if (string.IsNullOrWhiteSpace(normActual))
        {
            result.Status = TestOutcomeStatus.Echoue;
            result.Reason = "Réponse vide renvoyée par le modèle.";
            return result;
        }

        // 1. Vérifier les informations obligatoires (noms propres, dates, montants, références)
        var missingTokens = FindMissingTokens(normActual, testCase.RequiredTokens);
        if (missingTokens.Count > 0)
        {
            result.Status = TestOutcomeStatus.Echoue;
            result.Reason = $"Information(s) manquante(s) : {string.Join(", ", missingTokens)}.";
            return result;
        }

        // 2. Vérifier les termes interdits (synonymes non souhaités, délais inventés, etc.)
        var foundForbidden = FindForbiddenTerms(normActual, testCase.ForbiddenTerms);
        if (foundForbidden.Count > 0)
        {
            result.Status = TestOutcomeStatus.Echoue;
            result.Reason = $"Terme(s) interdit(s) détecté(s) : {string.Join(", ", foundForbidden)}.";
            return result;
        }

        // 2b. Vérification déterministe indépendante de conservation des informations sensibles
        var entityReport = SensitiveEntityGuard.Inspect(testCase.Input, actualOutput);
        if (entityReport.HasIssues)
        {
            result.Status = TestOutcomeStatus.Echoue;
            result.Reason = $"Information sensible altérée : {entityReport.Summary}.";
            return result;
        }

        // 3. Évaluation spécifique au mode
        if (testCase.Mode == CorrectionMode.Corriger)
        {
            return EvaluateCorriger(result, testCase, normInput, normExpected, normActual);
        }

        return EvaluateReformulationOrPro(result, testCase, normInput, normActual);
    }

    private static TestCaseResult EvaluateCorriger(
        TestCaseResult result,
        TestCase testCase,
        string normInput,
        string normExpected,
        string normActual)
    {
        // Correspondance exacte avec le résultat attendu ou une variante grammaticalement acceptable
        if (string.Equals(normActual, normExpected, StringComparison.Ordinal))
        {
            result.Status = TestOutcomeStatus.Reussi;
            result.Reason = "Correspondance exacte avec la correction attendue.";
            return result;
        }

        if (testCase.AcceptableOutputs.Any(alt => string.Equals(normActual, Normalize(alt), StringComparison.Ordinal)))
        {
            result.Status = TestOutcomeStatus.Reussi;
            result.Reason = "Correspond à une variante grammaticalement acceptable.";
            return result;
        }

        // Cas particulier : phrases déjà correctes -> toute modification est une erreur !
        if (string.Equals(testCase.Category, "Phrases déjà correctes", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(normActual, normInput, StringComparison.Ordinal))
        {
            result.Status = TestOutcomeStatus.Echoue;
            result.Reason = "Modification inutile détectée sur une phrase déjà correcte.";
            return result;
        }

        // Détection explicite d'un changement injustifié de personne grammaticale (je -> nous ou inverse)
        bool inputHasJe = FirstPersonSingularRegex().IsMatch(normInput);
        bool inputHasNous = FirstPersonPluralRegex().IsMatch(normInput);
        bool actualHasJe = FirstPersonSingularRegex().IsMatch(normActual);
        bool actualHasNous = FirstPersonPluralRegex().IsMatch(normActual);
        if ((inputHasJe && !actualHasJe && actualHasNous && !inputHasNous) ||
            (inputHasNous && !actualHasNous && actualHasJe && !inputHasJe))
        {
            result.Status = TestOutcomeStatus.Echoue;
            result.Reason = "Changement injustifié de pronom personnel / personne grammaticale.";
            return result;
        }

        // Évaluation stricte : toute erreur d'accent, de conjugaison, d'accord, de suppression ou d'ajout est un Échec honnête
        var diff = DiffService.Compare(normExpected, normActual);
        var details = new List<string>();
        if (diff.Summary.AddedCount > 0) details.Add($"{diff.Summary.AddedCount} ajout(s)");
        if (diff.Summary.RemovedCount > 0) details.Add($"{diff.Summary.RemovedCount} suppression(s)");
        if (diff.Summary.ModifiedCount > 0) details.Add($"{diff.Summary.ModifiedCount} modification(s)");

        result.Status = TestOutcomeStatus.Echoue;
        result.Reason = details.Count > 0
            ? $"Écart détecté ({string.Join(", ", details)})."
            : "Écart typographique détecté par rapport au texte attendu.";
        return result;
    }

    private static TestCaseResult EvaluateReformulationOrPro(
        TestCaseResult result,
        TestCase testCase,
        string normInput,
        string normActual)
    {
        // Aucun champ entre crochets [Prénom Nom], etc.
        var placeholderMatch = PlaceholderBracketRegex().Match(normActual);
        if (placeholderMatch.Success)
        {
            result.Status = TestOutcomeStatus.Echoue;
            result.Reason = $"Champ entre crochets interdit détecté : {placeholderMatch.Value}.";
            return result;
        }

        // Correspondance exacte avec l'exemple de référence
        if (string.Equals(normActual, Normalize(testCase.ExpectedOutput), StringComparison.Ordinal))
        {
            result.Status = TestOutcomeStatus.Reussi;
            result.Reason = "Correspond au texte de référence et respecte toutes les contraintes.";
            return result;
        }

        // Vérification cohérence de longueur
        double lengthRatio = (double)normActual.Length / Math.Max(1, normInput.Length);
        if (lengthRatio < 0.4 || lengthRatio > 3.2)
        {
            result.Status = TestOutcomeStatus.Echoue;
            result.Reason = $"Longueur incohérente (ratio {lengthRatio:F2} par rapport au texte original).";
            return result;
        }

        // Pour Reformuler/Professionnel, conserver honnêtement « À vérifier manuellement »
        // lorsque la formulation diffère de la référence.
        result.Status = TestOutcomeStatus.AVerifier;
        result.Reason = "Contraintes automatiques respectées (informations conservées, aucun champ interdit). Validation qualitative manuelle recommandée.";
        return result;
    }

    private static List<string> FindMissingTokens(string text, IEnumerable<string> requiredTokens)
    {
        var missing = new List<string>();
        foreach (string token in requiredTokens)
        {
            if (string.IsNullOrWhiteSpace(token)) continue;
            if (!text.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                string relaxedText = text.Replace('\u00A0', ' ').Replace('\u202F', ' ');
                string relaxedToken = token.Replace('\u00A0', ' ').Replace('\u202F', ' ');
                if (!relaxedText.Contains(relaxedToken, StringComparison.OrdinalIgnoreCase))
                {
                    missing.Add(token);
                }
            }
        }
        return missing;
    }

    private static List<string> FindForbiddenTerms(string text, IEnumerable<string> forbiddenTerms)
    {
        var found = new List<string>();
        foreach (string term in forbiddenTerms)
        {
            if (string.IsNullOrWhiteSpace(term)) continue;
            if (text.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                found.Add(term);
            }
        }
        return found;
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value
            .Replace("\r\n", "\n")
            .Replace("\r", "\n")
            .Replace('’', '\'')
            .Replace('\u00A0', ' ')
            .Replace('\u202F', ' ')
            .Trim();
    }
}
