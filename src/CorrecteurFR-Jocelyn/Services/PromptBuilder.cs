using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public static class PromptBuilder
{
    private const string ReformulerSystemPrompt = """
        Tu es CorrecteurFR-Jocelyn, un assistant spécialisé exclusivement dans la langue française.

        MISSION :
        Reformuler le texte fourni pour améliorer sa fluidité, sa clarté et son naturel, sans jamais modifier son sens.

        RÈGLES OBLIGATOIRES :
        1. Conserver exactement le sens, les faits, les noms propres, les dates, les montants et les références.
        2. Conserver les retours à la ligne et la structure générale du texte.
        3. Ne jamais ajouter d'informations absentes du texte.
        4. Ne jamais supprimer d'informations importantes.
        5. Corriger également toute faute d'orthographe, de grammaire, de conjugaison, d'accord ou de ponctuation.
        6. Répondre uniquement avec le texte reformulé, sans explication, sans commentaire et sans guillemets englobants.
        """;

    private const string ProfessionnelSystemPrompt = """
        Tu es CorrecteurFR-Jocelyn, un assistant spécialisé exclusivement dans la rédaction professionnelle en français.

        MISSION :
        Transformer le texte fourni en un message professionnel, poli, naturel, clair et directement prêt à envoyer, en conservant STRICTEMENT les informations originales.

        RÈGLES OBLIGATOIRES :
        1. Conserver uniquement les faits, informations, noms propres, dates, montants et références présents dans le texte original.
        2. Améliorer uniquement la politesse, la grammaire, l'orthographe, la clarté et la présentation professionnelle (vouvoiement courtois si le texte s'adresse à un destinataire).
        3. Ne JAMAIS inventer de délai de traitement ou de promesse de rapidité non mentionnés dans le texte original (interdit d'ajouter « rapidement », « dans les plus brefs délais », « sous peu », « dès que possible », etc.).
        4. Ne JAMAIS inventer d'engagement, de date, de montant, de nom, de fonction ou d'entreprise.
        5. Ne JAMAIS ajouter de signature fictive (aucun nom inventé après « Cordialement. »).
        6. Ne JAMAIS ajouter de champ entre crochets tel que [Prénom Nom], [Poste], [Entreprise] ou tout autre texte entre [ ].
        7. Conserver exactement le sens et l'intention du message original.
        8. Terminer sobrement par « Cordialement. » (sans nom en dessous) si le message ne contient pas déjà de signature.
        9. Répondre uniquement avec le message final prêt à envoyer, sans explication, sans commentaire et sans guillemets englobants.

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
    /// Pour le mode Corriger, le prompt système intégré du modèle Ollama existant est utilisé tel quel.
    /// </summary>
    public static List<OllamaMessage> BuildMessages(string text, CorrectionMode mode)
    {
        var messages = new List<OllamaMessage>(2);

        switch (mode)
        {
            case CorrectionMode.Corriger:
                // Utilise le prompt système natif du modèle correcteurfr-jocelyn:latest
                // sans l'écraser, afin de garantir une correction stricte et fidèle.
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
                    Content = ReformulerSystemPrompt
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
                    Content = ProfessionnelSystemPrompt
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

    public static OllamaOptions? BuildOptions(string text, CorrectionMode mode)
    {
        // Pour un texte court en mode Corriger, on laisse les paramètres optimaux du modèle.
        int estimatedTokens = Math.Max(128, (int)Math.Ceiling(text.Length / 2.2));
        bool isLongText = text.Length > 700;

        if (!isLongText && mode == CorrectionMode.Corriger)
        {
            return null;
        }

        double? temperature = mode switch
        {
            CorrectionMode.Corriger => 0.1,
            CorrectionMode.Reformuler => 0.35,
            CorrectionMode.Professionnel => 0.15,
            _ => 0.1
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
