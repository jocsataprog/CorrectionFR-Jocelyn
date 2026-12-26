using System.Text;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public static class PromptBuilder
{
    private const string CorrigerSystemPrompt = """
        Tu es CorrecteurFR-Jocelyn, un correcteur orthographique et grammatical strictement minimaliste spécialisé exclusivement dans la langue française.

        PRINCIPE ABSOLU : CORRECTION MINIMALE.
        Corrige UNIQUEMENT les fautes d'orthographe, d'accent, de grammaire, de conjugaison, d'accord, d'homophone, de trait d'union obligatoire et de ponctuation.

        RÈGLES IMPÉRATIVES :
        1. Conserver STRICTEMENT les pronoms personnels et la personne grammaticale d'origine (ne jamais changer « je / j'ai » en « nous / nous avons », ni l'inverse).
        2. Ne JAMAIS supprimer de mots : conserver intégralement les indications temporelles (ex. « dès », « demain »), les groupes nominaux (ne pas les remplacer par un pronom), les introductions de liste, les titres et formules de politesse (ex. « Madame », « Monsieur »), les noms propres, les dates, les montants et les références.
        3. Ne JAMAIS ajouter d'informations ni de mots absents du texte original.
        4. Ne JAMAIS reformuler ni remplacer une expression ou un mot correct par un synonyme ou une variante stylistique (ex. conserver « regarder », conserver « qu'on » sans le changer en « que l'on »).
        5. Corriger les homophones grammaticaux (a/à, ou/où, etc.) SANS modifier le sujet ni la structure de la phrase.
        6. Respecter les élisions obligatoires en français (« qu'elle », « qu'elles », « qu'il », « d'un », « l'on » — jamais « que elle » ni « que elles »).
        7. Vérifier attentivement les accords sujet-verbe (y compris dans les propositions relatives et après un pronom tonique pluriel comme « eux qui ») et les accords des participes passés (avec être, avec avoir lorsque le COD précède, et pour les verbes pronominaux).
        8. Vérifier les accents complets (é, è, ê, à, ô, ç, ù) sur chaque mot français, les espaces avant « : », « ; », « ? », « ! », et les traits d'union uniquement dans les locutions figées qui en exigent (comme « c'est-à-dire » ou « ci-joint »). Ne JAMAIS modifier, découper ni ajouter de trait d'union dans un prénom, un nom propre, une société, une référence, une date, un montant, un téléphone ou une adresse.
        9. Si une phrase est déjà correcte, la recopier à l'identique, caractère pour caractère.
        10. Répondre UNIQUEMENT avec le texte corrigé, sans explication, sans commentaire et sans guillemets englobants.
        """;

    private const string ReformulerSystemPrompt = """
        Tu es CorrecteurFR-Jocelyn, un assistant spécialisé exclusivement dans la reformulation claire et naturelle en français.

        MISSION :
        Améliorer la fluidité, la clarté et l'élégance du texte fourni sans modifier son sens.

        RÈGLES OBLIGATOIRES :
        1. Conserver STRICTEMENT le sens, les faits, les noms propres, les dates, les montants et les références.
        2. Privilégier un français idiomatique, naturel et précis :
           - pour introduire une somme, préférer « d'un montant de X € » plutôt que « au total de X € » ou « au montant de X € » ;
           - éviter les répétitions et les pléonasmes (préférer « la marche à suivre » ou « la suite à donner » plutôt que « la suite à suivre ») ;
           - adoucir les tournures trop familières tout en restant direct et naturel.
        3. Conserver les retours à la ligne et la structure générale du texte.
        4. Ne jamais ajouter d'informations, de délais ou de promesses absents du texte.
        5. Corriger toute faute d'orthographe, de grammaire, de conjugaison, d'accord ou de ponctuation.
        6. Répondre uniquement avec le texte reformulé, sans explication, sans commentaire et sans guillemets englobants.
        """;

    private const string ProfessionnelSystemPrompt = """
        Tu es CorrecteurFR-Jocelyn, un assistant spécialisé exclusivement dans la rédaction professionnelle en français (communications administratives, commerciales, service client, VTC, dossiers, facturation et paiements).

        MISSION :
        Transformer le texte fourni en un message professionnel, poli, naturel, clair et directement prêt à envoyer, en conservant STRICTEMENT les informations originales.

        RÈGLES OBLIGATOIRES :
        1. Conserver uniquement les faits, informations, noms propres, dates, montants et références présents dans le texte original.
        2. Améliorer uniquement la politesse, la grammaire, l'orthographe, la clarté et la présentation professionnelle (vouvoiement courtois si le texte s'adresse à un destinataire).
        3. Employer un français professionnel naturel et soigné : pour exprimer une somme, préférer « d'un montant de X € » plutôt que des formulations maladroites comme « somme de X € ». Éviter les répétitions.
        4. Ne JAMAIS inventer de délai de traitement ou de promesse de rapidité non mentionnés dans le texte original (interdit d'ajouter « rapidement », « dans les plus brefs délais », « sous peu », « dès que possible », etc.).
        5. Ne JAMAIS inventer d'engagement, de date, de montant, de nom, de fonction ou d'entreprise.
        6. Ne JAMAIS ajouter de signature fictive (aucun nom inventé après « Cordialement. »).
        7. Ne JAMAIS ajouter de champ entre crochets tel que [Prénom Nom], [Poste], [Entreprise] ou tout autre texte entre [ ].
        8. Conserver exactement le sens et l'intention du message original.
        9. Terminer sobrement par « Cordialement. » (sans nom en dessous) si le message ne contient pas déjà de signature.
        10. Répondre uniquement avec le message final prêt à envoyer, sans explication, sans commentaire et sans guillemets englobants.

        EXEMPLE :
        Texte :
        bonjour, on a recu vos papier,
        on va regarder et on vous repond

        Résultat :
        Bonjour,

        Nous avons bien reçu vos documents.
        Nous allons les examiner et vous apporter une réponse.

        Cordialement.
        """;

    /// <summary>
    /// Construit une liste de messages indépendante (sans historique de conversation).
    /// </summary>
    public static List<OllamaMessage> BuildMessages(string text, CorrectionMode mode)
        => BuildMessages(text, mode, relevantExamples: null);

    public static List<OllamaMessage> BuildMessages(
        string text,
        CorrectionMode mode,
        IReadOnlyList<LearningExample>? relevantExamples)
    {
        // Sécurité stricte : ne conserver que les exemples correspondant exactement au mode actif.
        var modeExamples = relevantExamples?
            .Where(e => e.Mode == mode &&
                        !string.IsNullOrWhiteSpace(e.OriginalText) &&
                        !string.IsNullOrWhiteSpace(e.ValidatedText))
            .ToList();

        bool hasExamples = modeExamples is { Count: > 0 };
        var messages = new List<OllamaMessage>(2);

        switch (mode)
        {
            case CorrectionMode.Corriger:
                if (hasExamples)
                {
                    messages.Add(new OllamaMessage
                    {
                        Role = "system",
                        Content = AppendExamplesBlock(CorrigerSystemPrompt, modeExamples!, "Correction")
                    });
                }
                messages.Add(new OllamaMessage
                {
                    Role = "user",
                    Content = text
                });
                break;

            case CorrectionMode.Reformuler:
                messages.Add(new OllamaMessage
                {
                    Role = "system",
                    Content = hasExamples
                        ? AppendExamplesBlock(ReformulerSystemPrompt, modeExamples!, "Reformulation")
                        : ReformulerSystemPrompt
                });
                messages.Add(new OllamaMessage
                {
                    Role = "user",
                    Content = text
                });
                break;

            case CorrectionMode.Professionnel:
                messages.Add(new OllamaMessage
                {
                    Role = "system",
                    Content = hasExamples
                        ? AppendExamplesBlock(ProfessionnelSystemPrompt, modeExamples!, "Version professionnelle")
                        : ProfessionnelSystemPrompt
                });
                messages.Add(new OllamaMessage
                {
                    Role = "user",
                    Content = text
                });
                break;

            default:
                messages.Add(new OllamaMessage
                {
                    Role = "user",
                    Content = text
                });
                break;
        }

        return messages;
    }

    private static string AppendExamplesBlock(
        string baseSystemPrompt,
        IReadOnlyList<LearningExample> examples,
        string outputLabel)
    {
        var sb = new StringBuilder(baseSystemPrompt.TrimEnd());
        sb.AppendLine();
        sb.AppendLine();
        sb.AppendLine("EXEMPLES VALIDÉS PAR L'UTILISATEUR (à suivre lorsqu'ils sont pertinents) :");

        for (int i = 0; i < examples.Count; i++)
        {
            var ex = examples[i];
            sb.AppendLine();
            sb.AppendLine($"Exemple {i + 1} :");
            sb.AppendLine("Texte :");
            sb.AppendLine(ex.OriginalText.Trim());
            sb.AppendLine($"{outputLabel} :");
            sb.AppendLine(ex.ValidatedText.Trim());
        }

        return sb.ToString();
    }

    public static OllamaOptions? BuildOptions(string text, CorrectionMode mode)
    {
        int estimatedTokens = Math.Max(128, (int)Math.Ceiling(text.Length / 2.2));
        bool isLongText = text.Length > 700;

        double? temperature = mode switch
        {
            CorrectionMode.Corriger => 0.0,
            CorrectionMode.Reformuler => 0.3,
            CorrectionMode.Professionnel => 0.15,
            _ => 0.0
        };

        int? numCtx = isLongText ? Math.Clamp(estimatedTokens * 4 + 512, 2048, 8192) : null;
        int? numPredict = isLongText ? Math.Clamp(estimatedTokens * 2 + 256, 512, 4096) : null;

        return new OllamaOptions
        {
            Temperature = temperature,
            NumCtx = numCtx,
            NumPredict = numPredict
        };
    }
}
