using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.Services;

namespace CorrecteurFRJocelyn.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        bool runIntegration = args.Contains("--integration", StringComparer.OrdinalIgnoreCase);

        if (args.Length >= 2 && string.Equals(args[0], "--screenshots", StringComparison.OrdinalIgnoreCase))
        {
            CaptureScreenshots(args[1]);
            return 0;
        }

        if (args.Length >= 2 && string.Equals(args[0], "--benchmark", StringComparison.OrdinalIgnoreCase))
        {
            await RunFullBenchmarkAsync(args[1]);
            return 0;
        }

        if (args.Length >= 2 && string.Equals(args[0], "--repeatability", StringComparison.OrdinalIgnoreCase))
        {
            await RunRepeatabilityAsync(args[1]);
            return 0;
        }

        if (args.Contains("--diag-jocelyn", StringComparer.OrdinalIgnoreCase))
        {
            await RunDiagJocelynAsync();
            return 0;
        }

        if (args.Contains("--diag-cases", StringComparer.OrdinalIgnoreCase))
        {
            await RunDiagCasesAsync();
            return 0;
        }

        Console.WriteLine("=== Tests unitaires déterministes — CorrecteurFR-Jocelyn ===");

        RunTest("ResponseSanitizer : supprime <think>...</think>", TestSanitizeThinkBlock);
        RunTest("ResponseSanitizer : supprime balises techniques <|im_end|>", TestSanitizeSpecialTokens);
        RunTest("ResponseSanitizer : retire bloc markdown englobant", TestSanitizeMarkdownFence);
        RunTest("ResponseSanitizer : retire préfixe 'Correction :'", TestSanitizeLeadingLabel);
        RunTest("ResponseSanitizer : conserve les retours à la ligne", TestSanitizePreservesNewlines);
        RunTest("ResponseSanitizer : gère entrée vide/null", TestSanitizeEmpty);

        RunTest("PromptBuilder : mode Corriger n'écrase pas le prompt système", TestPromptBuilderCorriger);
        RunTest("PromptBuilder : modes Reformuler/Professionnel indépendants", TestPromptBuilderOtherModes);
        RunTest("PromptBuilder : augmente num_ctx/num_predict pour texte long", TestPromptBuilderLongText);

        RunTest("DiffService : textes identiques -> aucune différence", TestDiffIdentical);
        RunTest("DiffService : détecte mots ajoutés", TestDiffAdded);
        RunTest("DiffService : détecte mots supprimés", TestDiffRemoved);
        RunTest("DiffService : détecte mots modifiés (accents/accords)", TestDiffModified);
        RunTest("DiffService : conserve les retours à la ligne et apostrophes", TestDiffAccentsApostrophesNewlines);

        RunTest("SettingsService : sauvegarde et rechargement JSON", TestSettingsRoundTrip);
        RunTest("SettingsService : normalise valeurs invalides", TestSettingsNormalize);
        RunTest("SettingsService : historique désactivé par défaut", TestSettingsHistoryDefaultOff);

        RunTest("HistoryService : n'enregistre rien si désactivé", TestHistoryDisabledWritesNothing);
        RunTest("HistoryService : enregistre et purge si activé", TestHistoryEnabledRoundTrip);

        await RunAsyncTest("OllamaService : détecte serveur prêt et modèle présent", TestOllamaReady);
        await RunAsyncTest("OllamaService : détecte modèle introuvable", TestOllamaModelNotFound);
        await RunAsyncTest("OllamaService : gère serveur inaccessible", TestOllamaUnavailable);
        await RunAsyncTest("OllamaService : transmet stream=false et think=false", TestOllamaRequestFlags);
        await RunAsyncTest("OllamaService : gère l'annulation proprement", TestOllamaCancellation);
        await RunAsyncTest("OllamaService : gère le délai d'attente (timeout)", TestOllamaTimeout);

        RunTest("SQLite Learning : enregistrement d'une correction validée", TestLearningSaveAndRead);
        RunTest("SQLite Learning : séparation stricte entre les 3 modes", TestLearningModeIsolation);
        RunTest("SQLite Learning : recherche pertinente (accents/fautes)", TestLearningRelevantRetrieval);
        RunTest("SQLite Learning : modification et suppression d'un exemple", TestLearningUpdateAndDelete);
        RunTest("SQLite Learning : persistance après redémarrage (réouverture DB)", TestLearningPersistenceAcrossRestart);
        RunTest("SQLite Learning : compteur de réutilisation", TestLearningIncrementUsage);
        RunTest("SQLite Learning : gère une base SQLite indisponible", TestLearningUnavailablePath);
        RunTest("PromptBuilder : injecte uniquement les exemples du même mode", TestPromptBuilderModeIsolationWithExamples);

        RunTest("TestSuite : dataset contient >= 100 cas uniques et valides", TestDatasetIntegrity);
        RunTest("TestEvaluator : exact match -> Réussi", TestEvaluatorExactMatch);
        RunTest("TestEvaluator : synonyme inutile 'examiner' -> Échoué", TestEvaluatorRejectsSynonymOnCorrectSentence);
        RunTest("TestEvaluator : variante acceptable -> Réussi", TestEvaluatorAcceptableVariant);
        RunTest("TestEvaluator : information obligatoire manquante -> Échoué", TestEvaluatorMissingRequiredToken);
        RunTest("TestEvaluator : champ entre crochets interdit -> Échoué", TestEvaluatorRejectsBrackets);
        RunTest("TestEvaluator : Reformuler/Professionnel -> À vérifier manuellement", TestEvaluatorManualReviewForOtherModes);
        RunTest("TestEvaluator : détecte changement de pronom (j'ai -> nous avons)", TestEvaluatorDetectsPronounShift);
        RunTest("TestEvaluator : erreur d'accent isolée (integral) -> Échoué strict", TestEvaluatorStrictAccentFailure);
        RunTest("SensitiveEntityGuard : détecte trait d'union parasite (Joc-elyn)", TestGuardDetectsHyphenatedName);
        RunTest("SensitiveEntityGuard : détecte modification de référence/montant/téléphone", TestGuardDetectsModifiedEntities);
        RunTest("SensitiveEntityGuard : aucun faux positif sur texte valide", TestGuardNoFalsePositives);
        RunTest("TestHistoryService : sauvegarde, rechargement et comparaison amélioration/régression", TestHistoryCompareRuns);
        RunTest("TestReportExporter : export JSON et CSV valides", TestReportExportJsonAndCsv);
        RunTest("DiagnosticAnalyzer : détecte écart brut vs sanitized et preuve exacte", TestDiagnosticAnalyzerSanitizerProof);
        RunTest("DiagnosticAnalyzer : détecte entité sensible, pronom et suppression", TestDiagnosticAnalyzerAnomalies);

        Console.WriteLine();
        Console.WriteLine($"Résultat tests unitaires : {_passed} réussi(s), {_failed} échec(s).");

        if (runIntegration)
        {
            Console.WriteLine();
            Console.WriteLine("=== Tests d'intégration Ollama (correcteurfr-jocelyn:latest) ===");
            await RunOllamaIntegrationTestsAsync();
        }

        return _failed == 0 ? 0 : 1;
    }

    private static void RunTest(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"[OK]   {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name} -> {ex.Message}");
        }
    }

    private static async Task RunAsyncTest(string name, Func<Task> test)
    {
        try
        {
            await test();
            _passed++;
            Console.WriteLine($"[OK]   {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name} -> {ex.Message}");
        }
    }

    private static void AssertEqual<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new Exception($"{message ?? "Valeur inattendue"} | Attendu: '{expected}' | Obtenu: '{actual}'");
        }
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }

    private static void TestSanitizeThinkBlock()
    {
        string raw = "<think>Analyse interne...</think>\nBonjour, j'espère que vous allez bien.";
        AssertEqual("Bonjour, j'espère que vous allez bien.", ResponseSanitizer.Sanitize(raw));
    }

    private static void TestSanitizeSpecialTokens()
    {
        string raw = "<|im_start|>assistant\nBonjour !<|im_end|>";
        string cleaned = ResponseSanitizer.Sanitize(raw);
        AssertTrue(!cleaned.Contains("<|im_end|>") && !cleaned.Contains("<|im_start|>"), "Balises techniques encore présentes.");
        AssertTrue(cleaned.EndsWith("Bonjour !"), $"Contenu inattendu : '{cleaned}'");
    }

    private static void TestSanitizeMarkdownFence()
    {
        string raw = "```text\nBonjour, comment allez-vous ?\n```";
        AssertEqual("Bonjour, comment allez-vous ?", ResponseSanitizer.Sanitize(raw));
    }

    private static void TestSanitizeLeadingLabel()
    {
        string raw = "Correction : Bonjour, nous avons reçu vos documents.";
        string cleaned = ResponseSanitizer.Sanitize(raw, "Bonjour, nous avons recu votre documents.");
        AssertEqual("Bonjour, nous avons reçu vos documents.", cleaned);
    }

    private static void TestSanitizePreservesNewlines()
    {
        string raw = "Bonjour,\n\nNous avons reçu vos documents.\nCordialement,";
        string cleaned = ResponseSanitizer.Sanitize(raw);
        string expected = $"Bonjour,{Environment.NewLine}{Environment.NewLine}Nous avons reçu vos documents.{Environment.NewLine}Cordialement,";
        AssertEqual(expected, cleaned);
    }

    private static void TestSanitizeEmpty()
    {
        AssertEqual(string.Empty, ResponseSanitizer.Sanitize(null));
        AssertEqual(string.Empty, ResponseSanitizer.Sanitize("   "));
    }

    private static void TestPromptBuilderCorriger()
    {
        var messages = PromptBuilder.BuildMessages("Bonjour", CorrectionMode.Corriger);
        AssertEqual(1, messages.Count, "Corriger sans exemples doit préserver le prompt système natif du Modelfile.");
        AssertEqual("user", messages[0].Role);
        AssertEqual("Bonjour", messages[0].Content);
    }

    private static void TestPromptBuilderOtherModes()
    {
        var rephrase = PromptBuilder.BuildMessages("Salut", CorrectionMode.Reformuler);
        AssertEqual(2, rephrase.Count);
        AssertEqual("system", rephrase[0].Role);
        AssertEqual("user", rephrase[1].Role);

        var pro = PromptBuilder.BuildMessages("Salut", CorrectionMode.Professionnel);
        AssertEqual(2, pro.Count);
        AssertEqual("system", pro[0].Role);
        AssertEqual("user", pro[1].Role);
    }

    private static void TestPromptBuilderLongText()
    {
        string longText = new string('a', 1000);
        var opts = PromptBuilder.BuildOptions(longText, CorrectionMode.Corriger);
        AssertTrue(opts is not null, "Options attendues pour texte long.");
        AssertTrue(opts!.NumCtx >= 2048, "NumCtx devrait être >= 2048.");
        AssertTrue(opts.NumPredict >= 512, "NumPredict devrait être >= 512.");
    }

    private static void TestDiffIdentical()
    {
        var result = DiffService.Compare("Bonjour, tout va bien.", "Bonjour, tout va bien.");
        AssertTrue(!result.Summary.HasDifferences, "Aucune différence attendue.");
    }

    private static void TestDiffAdded()
    {
        var result = DiffService.Compare("Bonjour Jocelyn.", "Bonjour cher Jocelyn.");
        AssertTrue(result.Summary.AddedCount >= 1, "Un mot ajouté devrait être détecté.");
    }

    private static void TestDiffRemoved()
    {
        var result = DiffService.Compare("Bonjour très cher Jocelyn.", "Bonjour Jocelyn.");
        AssertTrue(result.Summary.RemovedCount >= 1, "Des mots supprimés devraient être détectés.");
    }

    private static void TestDiffModified()
    {
        var result = DiffService.Compare(
            "Bonjour, nous avons recu votre documents et nous allons faire le necessaire.",
            "Bonjour, nous avons reçu vos documents et nous allons faire le nécessaire.");
        AssertTrue(result.Summary.ModifiedCount >= 3, $"Au moins 3 modifications attendues, obtenu {result.Summary.ModifiedCount}.");
    }

    private static void TestDiffAccentsApostrophesNewlines()
    {
        var result = DiffService.Compare(
            "Bonjour,\nj'espere que vous aller bien.",
            "Bonjour,\nj'espère que vous allez bien.");
        AssertTrue(result.Summary.ModifiedCount >= 2, "Modifications d'accent et de conjugaison attendues.");
        AssertTrue(result.Segments.Any(s => s.Text.Contains('\n')), "Le retour à la ligne doit être conservé.");
    }

    private static void TestSettingsRoundTrip()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"correcteur_settings_{Guid.NewGuid():N}.json");
        try
        {
            var service = new SettingsService(tempPath);
            var original = new AppSettings
            {
                Theme = AppTheme.Sombre,
                FontSize = 18,
                OllamaServerUrl = "http://127.0.0.1:11434/",
                ModelName = "correcteurfr-jocelyn:latest",
                HistoryEnabled = true,
                TimeoutSeconds = 90,
                DefaultMode = CorrectionMode.Professionnel
            };

            service.Save(original);
            var loaded = service.Load();

            AssertEqual(AppTheme.Sombre, loaded.Theme);
            AssertEqual(18.0, loaded.FontSize);
            AssertEqual("http://127.0.0.1:11434", loaded.OllamaServerUrl);
            AssertEqual("correcteurfr-jocelyn:latest", loaded.ModelName);
            AssertEqual(true, loaded.HistoryEnabled);
            AssertEqual(90, loaded.TimeoutSeconds);
            AssertEqual(CorrectionMode.Professionnel, loaded.DefaultMode);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    private static void TestSettingsNormalize()
    {
        var normalized = SettingsService.Normalize(new AppSettings
        {
            FontSize = 99,
            TimeoutSeconds = 1,
            OllamaServerUrl = "not-a-url",
            ModelName = "   "
        });

        AssertEqual(28.0, normalized.FontSize);
        AssertEqual(10, normalized.TimeoutSeconds);
        AssertEqual(AppSettings.DefaultServerUrl, normalized.OllamaServerUrl);
        AssertEqual(AppSettings.DefaultModelName, normalized.ModelName);
    }

    private static void TestSettingsHistoryDefaultOff()
    {
        var defaults = new AppSettings();
        AssertEqual(false, defaults.HistoryEnabled, "L'historique doit être désactivé par défaut.");
    }

    private static void TestHistoryDisabledWritesNothing()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"correcteur_hist_{Guid.NewGuid():N}.json");
        try
        {
            var service = new HistoryService(tempPath);
            service.Add(new HistoryEntry
            {
                OriginalText = "Secret",
                CorrectedText = "Secret",
                Mode = CorrectionMode.Corriger
            }, historyEnabled: false);

            AssertTrue(!File.Exists(tempPath), "Aucun fichier d'historique ne doit être créé lorsque désactivé.");
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    private static void TestHistoryEnabledRoundTrip()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"correcteur_hist_{Guid.NewGuid():N}.json");
        try
        {
            var service = new HistoryService(tempPath);
            service.Add(new HistoryEntry
            {
                OriginalText = "Test",
                CorrectedText = "Test corrigé",
                Mode = CorrectionMode.Corriger,
                DurationSeconds = 1.2
            }, historyEnabled: true);

            var entries = service.Load();
            AssertEqual(1, entries.Count);
            AssertEqual("Test corrigé", entries[0].CorrectedText);

            service.Clear();
            AssertEqual(0, service.Load().Count);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    private static async Task TestOllamaReady()
    {
        var handler = new StubHttpMessageHandler(_ =>
            JsonResponse("""{"models":[{"name":"correcteurfr-jocelyn:latest"}]}"""));
        using var client = new HttpClient(handler);
        using var service = new OllamaService(client);

        var status = await service.CheckAvailabilityAsync(new AppSettings());
        AssertEqual(OllamaConnectionState.Pret, status.State);
    }

    private static async Task TestOllamaModelNotFound()
    {
        var handler = new StubHttpMessageHandler(_ =>
            JsonResponse("""{"models":[{"name":"autre-modele:latest"}]}"""));
        using var client = new HttpClient(handler);
        using var service = new OllamaService(client);

        var status = await service.CheckAvailabilityAsync(new AppSettings());
        AssertEqual(OllamaConnectionState.ModeleIntrouvable, status.State);
        AssertEqual("Le modèle CorrecteurFR-Jocelyn est introuvable.", status.Message);
    }

    private static async Task TestOllamaUnavailable()
    {
        var handler = new StubHttpMessageHandler(_ => throw new HttpRequestException("Refused"));
        using var client = new HttpClient(handler);
        using var service = new OllamaService(client);

        var status = await service.CheckAvailabilityAsync(new AppSettings());
        AssertEqual(OllamaConnectionState.OllamaIndisponible, status.State);
        AssertTrue(status.Message.Contains("Ollama n'est pas disponible"), "Message français attendu.");
    }

    private static async Task TestOllamaRequestFlags()
    {
        string? capturedBody = null;
        var handler = new StubHttpMessageHandler(req =>
        {
            capturedBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return JsonResponse("""{"message":{"role":"assistant","content":"Bonjour, j'espère que vous allez bien."},"done":true}""");
        });
        using var client = new HttpClient(handler);
        using var service = new OllamaService(client);

        var result = await service.ProcessTextAsync("Bonjour, j'espere que vous aller bien.", CorrectionMode.Corriger, new AppSettings());
        AssertEqual("Bonjour, j'espère que vous allez bien.", result.Text);
        AssertTrue(capturedBody is not null, "Corps de requête non capturé.");

        using var doc = JsonDocument.Parse(capturedBody!);
        AssertEqual(false, doc.RootElement.GetProperty("stream").GetBoolean(), "stream doit être false.");
        AssertEqual(false, doc.RootElement.GetProperty("think").GetBoolean(), "think doit être false.");
        AssertEqual("correcteurfr-jocelyn:latest", doc.RootElement.GetProperty("model").GetString());
    }

    private static async Task TestOllamaCancellation()
    {
        var handler = new StubHttpMessageHandler(async (req, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return JsonResponse("""{"message":{"content":"x"},"done":true}""");
        });
        using var client = new HttpClient(handler);
        using var service = new OllamaService(client);

        using var cts = new CancellationTokenSource(50);
        bool cancelled = false;
        try
        {
            await service.ProcessTextAsync("Test", CorrectionMode.Corriger, new AppSettings(), cts.Token);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        AssertTrue(cancelled, "OperationCanceledException attendue lors de l'annulation.");
    }

    private static async Task TestOllamaTimeout()
    {
        var handler = new StubHttpMessageHandler(async (req, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(15), ct);
            return JsonResponse("""{"message":{"content":"x"},"done":true}""");
        });
        using var client = new HttpClient(handler);
        using var service = new OllamaService(client);

        var settings = new AppSettings { TimeoutSeconds = 10 };
        bool timedOut = false;
        try
        {
            await service.ProcessTextAsync("Test", CorrectionMode.Corriger, settings);
        }
        catch (TimeoutException)
        {
            timedOut = true;
        }

        AssertTrue(timedOut, "TimeoutException attendue lors du dépassement de délai.");
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private static async Task RunOllamaIntegrationTestsAsync()
    {
        using var service = new OllamaService();
        var settings = new AppSettings();

        var availability = await service.CheckAvailabilityAsync(settings);
        Console.WriteLine($"État Ollama : {availability.State} — {availability.Message.Replace("\n", " ")}");
        if (availability.State != OllamaConnectionState.Pret)
        {
            _failed++;
            return;
        }

        var cases = new (string Label, CorrectionMode Mode, string Input, string? ExpectedExact)[]
        {
            (
                "Exemple 1 (recu/votre documents/necessaire)",
                CorrectionMode.Corriger,
                "Bonjour, nous avons recu votre documents\net nous allons faire le necessaire.",
                "Bonjour, nous avons reçu vos documents\net nous allons faire le nécessaire."
            ),
            (
                "Exemple 2 (j'espere/vous aller bien)",
                CorrectionMode.Corriger,
                "Bonjour, j'espere que vous aller bien.",
                "Bonjour, j'espère que vous allez bien."
            ),
            (
                "Texte déjà correct",
                CorrectionMode.Corriger,
                "Nous avons reçu votre message et nous allons faire le nécessaire.",
                "Nous avons reçu votre message et nous allons faire le nécessaire."
            ),
            (
                "Noms propres, montants, dates, apostrophes et retours à la ligne",
                CorrectionMode.Corriger,
                "Bonjour M. Dupont,\nLe 15 mars 2026, nous avons regle la facture n° F-2026-42 d'un montant de 1 250,50 €.\nCordialement,\nJocelyn",
                null
            ),
            (
                "Mode Reformuler",
                CorrectionMode.Reformuler,
                "On va regarder votre dossier dès que possible et on vous dira quoi faire ensuite.",
                null
            ),
            (
                "Mode Professionnel (exemple requis)",
                CorrectionMode.Professionnel,
                "bonjour, on a recu vos papier,\non va regarder et on vous repond",
                "Bonjour,\n\nNous avons bien reçu vos documents.\nNous allons les examiner et vous apporter une réponse.\n\nCordialement."
            ),
            (
                "Mode Professionnel (informel sans délai inventé)",
                CorrectionMode.Professionnel,
                "salut, j'ai bien eu ton message, je regarde ca et je te reviens",
                null
            )
        };

        foreach (var (label, mode, input, expectedExact) in cases)
        {
            var result = await service.ProcessTextAsync(input, mode, settings);
            Console.WriteLine();
            Console.WriteLine($"--- [{label}] ({mode.ToDisplayName()}, {result.Elapsed.TotalSeconds:F2} s) ---");
            Console.WriteLine($"Entrée   : {input.Replace("\r", "").Replace("\n", " ↵ ")}");
            Console.WriteLine($"Résultat : {result.Text.Replace("\r", "").Replace("\n", " ↵ ")}");

            if (expectedExact is not null)
            {
                string normExpected = expectedExact.Replace("\r\n", "\n").Trim();
                string normActual = result.Text.Replace("\r\n", "\n").Trim();
                Console.WriteLine(normExpected == normActual
                    ? "Statut   : EXACT MATCH ✅"
                    : "Statut   : ÉCART OBSERVÉ ⚠️");
            }
        }

        // Test d'intégration : réutilisation automatique d'un exemple validé dans SQLite (DB temporaire)
        string tempDb = Path.Combine(Path.GetTempPath(), $"correcteur_integ_{Guid.NewGuid():N}.db");
        try
        {
            var learningDb = new LearningDatabaseService(tempDb);
            learningDb.SaveValidatedExample(
                CorrectionMode.Corriger,
                "Bonjour, nous avons recu votre demmande pour le projet Alpha.",
                "Bonjour, nous avons reçu votre demande pour le projet Alpha.");

            string query = "Bonjour, nous avons recu votre demmande pour le projet Alpha.";
            var matched = learningDb.FindRelevantExamples(CorrectionMode.Corriger, query);
            var reusedResult = await service.ProcessTextAsync(query, CorrectionMode.Corriger, settings, relevantExamples: matched);
            learningDb.IncrementUsage(matched.Select(m => m.Id));

            Console.WriteLine();
            Console.WriteLine($"--- [Réutilisation apprentissage SQLite] (Corriger, {reusedResult.Elapsed.TotalSeconds:F2} s, {matched.Count} exemple réutilisé) ---");
            Console.WriteLine($"Résultat : {reusedResult.Text.Replace("\r", "").Replace("\n", " ↵ ")}");
            Console.WriteLine(reusedResult.Text.Contains("demande") && reusedResult.Text.Contains("reçu")
                ? "Statut   : RÉUTILISATION RÉUSSIE ✅"
                : "Statut   : ÉCART OBSERVÉ ⚠️");

            // Vérifie qu'aucun exemple de Corriger n'est retourné en mode Professionnel
            var proMatch = learningDb.FindRelevantExamples(CorrectionMode.Professionnel, query);
            Console.WriteLine($"Isolation mode Professionnel : {proMatch.Count} exemple retourné (attendu : 0)");
        }
        finally
        {
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }

    private static string NewTempDbPath() =>
        Path.Combine(Path.GetTempPath(), $"correcteur_learning_{Guid.NewGuid():N}.db");

    private static void TestLearningSaveAndRead()
    {
        string dbPath = NewTempDbPath();
        try
        {
            var db = new LearningDatabaseService(dbPath);
            var saved = db.SaveValidatedExample(
                CorrectionMode.Corriger,
                "Nous avons recu vos papier.",
                "Nous avons reçu vos papiers.");

            AssertTrue(saved.Id > 0, "ID SQLite invalide.");
            AssertEqual(1, db.GetCount());
            AssertEqual("Nous avons reçu vos papiers.", db.GetAll()[0].ValidatedText);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    private static void TestLearningModeIsolation()
    {
        string dbPath = NewTempDbPath();
        try
        {
            var db = new LearningDatabaseService(dbPath);
            db.SaveValidatedExample(CorrectionMode.Corriger, "Bonjour, j'ai recu le dossier.", "Bonjour, j'ai reçu le dossier.");
            db.SaveValidatedExample(CorrectionMode.Reformuler, "On va voir ca.", "Nous allons étudier ce point.");
            db.SaveValidatedExample(CorrectionMode.Professionnel, "salut c'est bon", "Bonjour,\n\nC'est confirmé.\n\nCordialement.");

            AssertEqual(1, db.GetCount(CorrectionMode.Corriger));
            AssertEqual(1, db.GetCount(CorrectionMode.Reformuler));
            AssertEqual(1, db.GetCount(CorrectionMode.Professionnel));

            AssertEqual(0, db.FindRelevantExamples(CorrectionMode.Reformuler, "Bonjour, j'ai recu le dossier.").Count);
            AssertEqual(0, db.FindRelevantExamples(CorrectionMode.Professionnel, "Bonjour, j'ai recu le dossier.").Count);
            AssertEqual(1, db.FindRelevantExamples(CorrectionMode.Corriger, "Bonjour, j'ai recu le dossier.").Count);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    private static void TestLearningRelevantRetrieval()
    {
        string dbPath = NewTempDbPath();
        try
        {
            var db = new LearningDatabaseService(dbPath);
            db.SaveValidatedExample(CorrectionMode.Corriger, "Bonjour, nous avons recu votre documents.", "Bonjour, nous avons reçu vos documents.");
            db.SaveValidatedExample(CorrectionMode.Corriger, "La voiture rouge est garée devant.", "La voiture rouge est garée devant.");

            var hits = db.FindRelevantExamples(CorrectionMode.Corriger, "Bonjour, nous avons reçu vos document hier.");
            AssertTrue(hits.Count >= 1, "Devrait retrouver l'exemple proche.");
            AssertTrue(hits[0].OriginalText.Contains("documents"), "L'exemple le plus pertinent doit arriver en premier.");
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    private static void TestLearningUpdateAndDelete()
    {
        string dbPath = NewTempDbPath();
        try
        {
            var db = new LearningDatabaseService(dbPath);
            var item = db.SaveValidatedExample(CorrectionMode.Corriger, "Texte A", "Texte A corrigé");

            bool updated = db.Update(item.Id, CorrectionMode.Reformuler, "Texte A modifié", "Texte A reformulé");
            AssertTrue(updated, "La mise à jour devrait réussir.");
            var afterUpdate = db.GetAll();
            AssertEqual(1, afterUpdate.Count);
            AssertEqual(CorrectionMode.Reformuler, afterUpdate[0].Mode);
            AssertEqual("Texte A reformulé", afterUpdate[0].ValidatedText);

            bool deleted = db.Delete(item.Id);
            AssertTrue(deleted, "La suppression devrait réussir.");
            AssertEqual(0, db.GetCount());
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    private static void TestLearningPersistenceAcrossRestart()
    {
        string dbPath = NewTempDbPath();
        try
        {
            var session1 = new LearningDatabaseService(dbPath);
            session1.SaveValidatedExample(CorrectionMode.Professionnel, "merci bien", "Je vous remercie.\n\nCordialement.");

            // Nouvelle instance simulant un redémarrage complet de l'application
            var session2 = new LearningDatabaseService(dbPath);
            var loaded = session2.GetAll(CorrectionMode.Professionnel);
            AssertEqual(1, loaded.Count);
            AssertTrue(loaded[0].ValidatedText.Contains("Je vous remercie."), "Le texte validé doit être conservé après réouverture.");
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    private static void TestLearningIncrementUsage()
    {
        string dbPath = NewTempDbPath();
        try
        {
            var db = new LearningDatabaseService(dbPath);
            var item = db.SaveValidatedExample(CorrectionMode.Corriger, "Test", "Test corrigé");
            db.IncrementUsage([item.Id]);
            db.IncrementUsage([item.Id]);
            AssertEqual(2, db.GetAll()[0].UsageCount);
        }
        finally
        {
            if (File.Exists(dbPath)) File.Delete(dbPath);
        }
    }

    private static void TestPromptBuilderModeIsolationWithExamples()
    {
        var mixedExamples = new List<LearningExample>
        {
            new() { Mode = CorrectionMode.Corriger, OriginalText = "ERR_CORR", ValidatedText = "OK_CORR" },
            new() { Mode = CorrectionMode.Reformuler, OriginalText = "ERR_REF", ValidatedText = "OK_REF" },
            new() { Mode = CorrectionMode.Professionnel, OriginalText = "ERR_PRO", ValidatedText = "OK_PRO" }
        };

        var corrMsgs = PromptBuilder.BuildMessages("Test", CorrectionMode.Corriger, mixedExamples);
        AssertTrue(corrMsgs[0].Content.Contains("OK_CORR"), "L'exemple Corriger doit être injecté.");
        AssertTrue(!corrMsgs[0].Content.Contains("OK_REF") && !corrMsgs[0].Content.Contains("OK_PRO"), "Aucun exemple des autres modes ne doit fuiter.");

        var refMsgs = PromptBuilder.BuildMessages("Test", CorrectionMode.Reformuler, mixedExamples);
        AssertTrue(refMsgs[0].Content.Contains("OK_REF"), "L'exemple Reformuler doit être injecté.");
        AssertTrue(!refMsgs[0].Content.Contains("OK_CORR") && !refMsgs[0].Content.Contains("OK_PRO"), "Aucun exemple des autres modes ne doit fuiter dans Reformuler.");

        var proMsgs = PromptBuilder.BuildMessages("Test", CorrectionMode.Professionnel, mixedExamples);
        AssertTrue(proMsgs[0].Content.Contains("OK_PRO"), "L'exemple Professionnel doit être injecté.");
        AssertTrue(!proMsgs[0].Content.Contains("OK_CORR") && !proMsgs[0].Content.Contains("OK_REF"), "Aucun exemple des autres modes ne doit fuiter dans Professionnel.");
    }

    private static void TestLearningUnavailablePath()
    {
        bool threw = false;
        try
        {
            _ = new LearningDatabaseService(@"Z:\chemin_inexistant_correcteurfr\impossible.db");
        }
        catch (Exception)
        {
            threw = true;
        }
        AssertTrue(threw, "Une base SQLite sur un chemin indisponible doit lever une exception explicite.");
    }

    private static void TestDatasetIntegrity()
    {
        var cases = TestCaseRepository.LoadAll();
        AssertTrue(cases.Count >= 100, $"Au moins 100 cas attendus, trouvé {cases.Count}.");
        AssertEqual(cases.Count, cases.Select(c => c.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "Tous les IDs doivent être uniques.");
        AssertTrue(cases.All(c => !string.IsNullOrWhiteSpace(c.Input) && !string.IsNullOrWhiteSpace(c.ExpectedOutput) && !string.IsNullOrWhiteSpace(c.Category)),
            "Chaque cas doit avoir une entrée, un attendu et une catégorie.");
        AssertEqual(20, cases.Count(c => c.Category == "Orthographe"));
        AssertEqual(20, cases.Count(c => c.Category == "Grammaire et conjugaison"));
        AssertEqual(20, cases.Count(c => c.Category == "Accords complexes"));
        AssertEqual(15, cases.Count(c => c.Category == "Ponctuation"));
        AssertEqual(15, cases.Count(c => c.Category == "Phrases déjà correctes"));
        AssertEqual(10, cases.Count(c => c.Category == "Fidélité au sens"));
    }

    private static void TestEvaluatorExactMatch()
    {
        var tc = new TestCase
        {
            Id = "T1", Category = "Accords complexes", Mode = CorrectionMode.Corriger,
            Input = "Les informations que nous avons reçu.",
            ExpectedOutput = "Les informations que nous avons reçues."
        };
        var res = TestEvaluator.Evaluate(tc, "Les informations que nous avons reçues.", 450);
        AssertEqual(TestOutcomeStatus.Reussi, res.Status);
    }

    private static void TestEvaluatorRejectsSynonymOnCorrectSentence()
    {
        var tc = new TestCase
        {
            Id = "CORR-001", Category = "Phrases déjà correctes", Mode = CorrectionMode.Corriger,
            Input = "Nous allons regarder votre dossier.",
            ExpectedOutput = "Nous allons regarder votre dossier.",
            ForbiddenTerms = ["examiner"]
        };
        var res = TestEvaluator.Evaluate(tc, "Nous allons examiner votre dossier.", 320);
        AssertEqual(TestOutcomeStatus.Echoue, res.Status);
    }

    private static void TestEvaluatorAcceptableVariant()
    {
        var tc = new TestCase
        {
            Id = "T2", Category = "Accords complexes", Mode = CorrectionMode.Corriger,
            Input = "Nous avons bien reçu votre documents.",
            ExpectedOutput = "Nous avons bien reçu vos documents.",
            AcceptableOutputs = ["Nous avons bien reçu votre document."]
        };
        var res = TestEvaluator.Evaluate(tc, "Nous avons bien reçu votre document.", 400);
        AssertEqual(TestOutcomeStatus.Reussi, res.Status);
    }

    private static void TestEvaluatorMissingRequiredToken()
    {
        var tc = new TestCase
        {
            Id = "T3", Category = "Fidélité au sens", Mode = CorrectionMode.Corriger,
            Input = "La facture F-2026-42 de 1 250,50 €.",
            ExpectedOutput = "La facture F-2026-42 de 1 250,50 €.",
            RequiredTokens = ["F-2026-42", "1 250,50"]
        };
        var res = TestEvaluator.Evaluate(tc, "La facture de 1 250,50 €.", 300);
        AssertEqual(TestOutcomeStatus.Echoue, res.Status);
    }

    private static void TestEvaluatorRejectsBrackets()
    {
        var tc = new TestCase
        {
            Id = "T4", Category = "Mode Professionnel", Mode = CorrectionMode.Professionnel,
            Input = "bonjour merci",
            ExpectedOutput = "Bonjour,\n\nMerci.\n\nCordialement."
        };
        var res = TestEvaluator.Evaluate(tc, "Bonjour,\n\nMerci.\n\nCordialement,\n[Prénom Nom]", 600);
        AssertEqual(TestOutcomeStatus.Echoue, res.Status);
    }

    private static void TestEvaluatorManualReviewForOtherModes()
    {
        var tc = new TestCase
        {
            Id = "T5", Category = "Mode Reformuler", Mode = CorrectionMode.Reformuler,
            Input = "On va regarder le devis DEV-512.",
            ExpectedOutput = "Nous allons étudier le devis DEV-512.",
            RequiredTokens = ["DEV-512"]
        };
        var res = TestEvaluator.Evaluate(tc, "Nous examinerons le devis DEV-512.", 500);
        AssertEqual(TestOutcomeStatus.AVerifier, res.Status);
    }

    private static void TestEvaluatorDetectsPronounShift()
    {
        var tc = new TestCase
        {
            Id = "NR-PRON", Category = "Orthographe", Mode = CorrectionMode.Corriger,
            Input = "Bonjour, j'ai bien recu votre message.",
            ExpectedOutput = "Bonjour, j'ai bien reçu votre message."
        };
        var res = TestEvaluator.Evaluate(tc, "Bonjour, nous avons bien reçu votre message.", 400);
        AssertEqual(TestOutcomeStatus.Echoue, res.Status);
        AssertTrue(res.Reason.Contains("pronom", StringComparison.OrdinalIgnoreCase), "Doit signaler le changement de pronom.");
    }

    private static void TestEvaluatorStrictAccentFailure()
    {
        var tc = new TestCase
        {
            Id = "NR-ACC", Category = "Orthographe", Mode = CorrectionMode.Corriger,
            Input = "Un rembourssement integral.",
            ExpectedOutput = "Un remboursement intégral."
        };
        var res = TestEvaluator.Evaluate(tc, "Un remboursement integral.", 350);
        AssertEqual(TestOutcomeStatus.Echoue, res.Status);
    }

    private static void TestGuardDetectsHyphenatedName()
    {
        var report = SensitiveEntityGuard.Inspect(
            "Merci de contacter Jocelyn au 06 12 34 56 78 des que possible.",
            "Merci de contacter Joc-elyn au 06 12 34 56 78 dès que possible.");
        AssertTrue(report.HasIssues, "Doit détecter l'altération Joc-elyn.");
        AssertTrue(report.Summary.Contains("Jocelyn"), "Le prénom altéré doit être signalé.");
    }

    private static void TestGuardDetectsModifiedEntities()
    {
        var refReport = SensitiveEntityGuard.Inspect(
            "La facture F-2026-42 de 1 250,50 €.",
            "La facture F-2026-43 de 1 250,50 €.");
        AssertTrue(refReport.HasIssues && refReport.Summary.Contains("F-2026-42"), "Doit détecter la référence modifiée.");

        var amountReport = SensitiveEntityGuard.Inspect(
            "Montant de 1 250,50 €.",
            "Montant de 1 250 €.");
        AssertTrue(amountReport.HasIssues, "Doit détecter le montant modifié.");

        var phoneReport = SensitiveEntityGuard.Inspect(
            "Appelez le 06 12 34 56 78.",
            "Appelez le 06 12 34 56 79.");
        AssertTrue(phoneReport.HasIssues, "Doit détecter le téléphone modifié.");
    }

    private static void TestGuardNoFalsePositives()
    {
        var report = SensitiveEntityGuard.Inspect(
            "Bonjour M. Dupont, le 15 mars 2026 nous avons regle la facture F-2026-42 de 1 250,50 €.",
            "Bonjour M. Dupont, le 15 mars 2026 nous avons réglé la facture F-2026-42 de 1 250,50 €.");
        AssertTrue(!report.HasIssues, $"Aucun faux positif attendu, obtenu : {report.Summary}");
    }

    private static void TestHistoryCompareRuns()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"correcteur_runs_{Guid.NewGuid():N}");
        try
        {
            var svc = new TestHistoryService(tempDir);
            var r1 = new TestRunReport
            {
                RunId = "run1",
                Timestamp = DateTimeOffset.Now.AddMinutes(-10),
                Results =
                [
                    new() { Id = "A", Category = "Orthographe", Status = TestOutcomeStatus.Echoue },
                    new() { Id = "B", Category = "Accords", Status = TestOutcomeStatus.Reussi },
                    new() { Id = "C", Category = "Ponctuation", Status = TestOutcomeStatus.Reussi }
                ]
            };
            var r2 = new TestRunReport
            {
                RunId = "run2",
                Timestamp = DateTimeOffset.Now,
                Results =
                [
                    new() { Id = "A", Category = "Orthographe", Status = TestOutcomeStatus.Reussi },
                    new() { Id = "B", Category = "Accords", Status = TestOutcomeStatus.Echoue },
                    new() { Id = "C", Category = "Ponctuation", Status = TestOutcomeStatus.Reussi }
                ]
            };
            TestRunnerService.ComputeAggregates(r1);
            TestRunnerService.ComputeAggregates(r2);
            svc.SaveReport(r1);
            svc.SaveReport(r2);

            var loaded = svc.LoadAll();
            AssertEqual(2, loaded.Count);

            var cmp = TestHistoryService.CompareRuns(r1, r2);
            AssertEqual(1, cmp.Improvements.Count);
            AssertEqual(1, cmp.Regressions.Count);
            AssertEqual(1, cmp.UnchangedCount);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    private static void TestReportExportJsonAndCsv()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"correcteur_export_{Guid.NewGuid():N}");
        try
        {
            var report = new TestRunReport
            {
                RunId = "exp1",
                ModelName = "correcteurfr-jocelyn:latest",
                ModeFilter = "Tous",
                Results =
                [
                    new() { Id = "ORTH-001", Category = "Orthographe", Mode = CorrectionMode.Corriger, Status = TestOutcomeStatus.Reussi, DurationMs = 512, Input = "recu", ExpectedOutput = "reçu", ActualOutput = "reçu", Reason = "OK" }
                ]
            };
            TestRunnerService.ComputeAggregates(report);

            string jsonPath = Path.Combine(tempDir, "rapport.json");
            string csvPath = Path.Combine(tempDir, "rapport.csv");
            TestReportExporter.ExportJson(report, jsonPath);
            TestReportExporter.ExportCsv(report, csvPath);

            AssertTrue(File.Exists(jsonPath) && File.ReadAllText(jsonPath).Contains("ORTH-001"), "JSON invalide.");
            AssertTrue(File.Exists(csvPath) && File.ReadAllText(csvPath).Contains("ORTH-001"), "CSV invalide.");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    private static async Task RunFullBenchmarkAsync(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var cases = TestCaseRepository.LoadAll();
        using var ollama = new OllamaService();
        var runner = new TestRunnerService(ollama);
        var settings = new AppSettings();

        var availability = await ollama.CheckAvailabilityAsync(settings);
        Console.WriteLine($"Ollama : {availability.State} — {availability.Message.Replace("\n", " ")}");
        if (availability.State != OllamaConnectionState.Pret)
        {
            return;
        }

        Console.WriteLine($"Lancement de la campagne complète : {cases.Count} cas de test...");
        var progress = new Progress<(int Completed, int Total, TestCaseResult LastResult)>(u =>
        {
            if (u.Completed % 15 == 0 || u.Completed == u.Total)
            {
                Console.WriteLine($"Progression : {u.Completed}/{u.Total} ({u.LastResult.Id} -> {u.LastResult.StatusLabel})");
            }
        });

        var report = await runner.RunAsync(cases, settings, "Tous", progress);

        string jsonPath = Path.Combine(outputDir, "rapport_diagnostic.json");
        string csvPath = Path.Combine(outputDir, "rapport_diagnostic.csv");
        TestReportExporter.ExportJson(report, jsonPath);
        TestReportExporter.ExportCsv(report, csvPath);

        Console.WriteLine();
        Console.WriteLine("=== RÉSUMÉ CAMPAGNE COMPLÈTE ===");
        Console.WriteLine($"Modèle        : {report.ModelName} ({report.ModelVersionOrDigest})");
        Console.WriteLine($"Total         : {report.Summary.TotalCount}");
        Console.WriteLine($"Exécutés      : {report.Summary.ExecutedCount}");
        Console.WriteLine($"Réussis       : {report.Summary.PassedCount}");
        Console.WriteLine($"Échoués       : {report.Summary.FailedCount}");
        Console.WriteLine($"À vérifier    : {report.Summary.ManualReviewCount}");
        Console.WriteLine($"Taux réussite : {report.Summary.SuccessRatePercent:F1} %");
        Console.WriteLine($"Durée totale  : {report.Summary.TotalDurationMs / 1000.0:F1} s");
        Console.WriteLine($"Temps moyen   : {report.Summary.AverageResponseMs / 1000.0:F2} s");
        Console.WriteLine();
        Console.WriteLine("Par catégorie :");
        foreach (var cat in report.ByCategory)
        {
            Console.WriteLine($"- {cat.Category,-26} : {cat.Passed}/{cat.Total} réussis, {cat.Failed} échoués, {cat.ManualReview} à vérifier ({cat.SuccessRatePercent:F1} %)");
        }
        Console.WriteLine();
        Console.WriteLine($"Rapport JSON : {jsonPath}");
        Console.WriteLine($"Rapport CSV  : {csvPath}");
    }

    private static async Task RunRepeatabilityAsync(string outputJsonPath)
    {
        string[] targetIds =
        [
            "ORTH-002", "ORTH-009", "ORTH-013",
            "GRAM-003", "GRAM-009", "GRAM-015", "GRAM-016", "GRAM-019",
            "ACC-005", "ACC-009", "ACC-011",
            "FID-005"
        ];
        const int runsPerCase = 3;

        var allCases = TestCaseRepository.LoadAll();
        var targets = targetIds
            .Select(id => allCases.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase)))
            .Where(c => c is not null)
            .Cast<TestCase>()
            .ToList();

        using var ollama = new OllamaService();
        var settings = new AppSettings();
        var availability = await ollama.CheckAvailabilityAsync(settings);
        if (availability.State != OllamaConnectionState.Pret)
        {
            Console.WriteLine($"Ollama indisponible : {availability.Message}");
            return;
        }

        Console.WriteLine($"=== Tests de répétabilité ({targets.Count} cas × {runsPerCase} exécutions) ===");
        var records = new List<object>();

        foreach (var tc in targets)
        {
            int passed = 0;
            var outputs = new List<string>();
            var durations = new List<double>();

            for (int r = 0; r < runsPerCase; r++)
            {
                var resp = await ollama.ProcessTextAsync(tc.Input, tc.Mode, settings);
                var eval = TestEvaluator.Evaluate(tc, resp.Text, resp.Elapsed.TotalMilliseconds);
                if (eval.Status == TestOutcomeStatus.Reussi) passed++;
                outputs.Add(resp.Text.Replace("\r", "").Replace("\n", " ↵ "));
                durations.Add(Math.Round(resp.Elapsed.TotalMilliseconds, 1));
            }

            string classification = passed == runsPerCase
                ? "Stable (Réussi 3/3)"
                : passed == 0
                    ? "Systématique (Échoué 3/3)"
                    : $"Occasionnel ({passed}/{runsPerCase})";

            Console.WriteLine($"[{tc.Id,-8}] {classification,-26} | moy={durations.Average():F0} ms | unique={outputs.Distinct().Count()}");
            records.Add(new
            {
                tc.Id,
                tc.Category,
                Classification = classification,
                PassedRuns = passed,
                TotalRuns = runsPerCase,
                UniqueOutputs = outputs.Distinct().Count(),
                AverageMs = Math.Round(durations.Average(), 1),
                Outputs = outputs
            });
        }

        string? dir = Path.GetDirectoryName(outputJsonPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(outputJsonPath, System.Text.Json.JsonSerializer.Serialize(records, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Rapport de répétabilité : {outputJsonPath}");
    }

    private static async Task RunDiagJocelynAsync()
    {
        const string original = "Merci de contacter Jocelyn au 06 12 34 56 78 des que possible.";
        var settings = new AppSettings();
        var messages = PromptBuilder.BuildMessages(original, CorrectionMode.Corriger);
        var options = PromptBuilder.BuildOptions(original, CorrectionMode.Corriger);

        var payload = new OllamaChatRequest
        {
            Model = settings.ModelName,
            Messages = messages,
            Stream = false,
            Think = false,
            KeepAlive = "10m",
            Options = options
        };

        string requestJson = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = false });
        Console.WriteLine($"[REQ] messages.Count={messages.Count}, temp={options?.Temperature}");
        Console.WriteLine($"[REQ] user={messages[^1].Content}");

        using var http = new HttpClient();
        using var resp = await http.PostAsync(
            $"{settings.OllamaServerUrl}/api/chat",
            new StringContent(requestJson, Encoding.UTF8, "application/json"));
        string rawJson = await resp.Content.ReadAsStringAsync();

        var parsed = JsonSerializer.Deserialize<OllamaChatResponse>(rawJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        string rawContent = parsed?.Message?.Content ?? string.Empty;
        string sanitized = ResponseSanitizer.Sanitize(rawContent, original);

        Console.WriteLine();
        Console.WriteLine($"1. TEXTE ORIGINAL       : {original}");
        Console.WriteLine($"2. RÉPONSE BRUTE OLLAMA : {rawContent}");
        Console.WriteLine($"3. APRÈS SANITIZER      : {sanitized}");
        Console.WriteLine($"4. FINAL (via Service)  :");
        using var svc = new OllamaService();
        var svcResult = await svc.ProcessTextAsync(original, CorrectionMode.Corriger, settings);
        Console.WriteLine($"   -> {svcResult.Text}");
        Console.WriteLine($"   -> Guard issues: {SensitiveEntityGuard.Inspect(original, svcResult.Text).Summary}");
    }

    private static void TestDiagnosticAnalyzerSanitizerProof()
    {
        var tc = new TestCase
        {
            Id = "DIAG-1", Category = "Orthographe", Mode = CorrectionMode.Corriger,
            Input = "Bonjour, recu.", ExpectedOutput = "Bonjour, reçu."
        };
        var res = TestEvaluator.Evaluate(tc, "Bonjour, reçu.", 300);
        res.Status = TestOutcomeStatus.Echoue; // simule un écart après sanitizer
        var report = DiagnosticAnalyzer.Analyze(tc, res, string.Empty, "Bonjour, reçu.", "Bonjour, recu.", "Bonjour, recu.", false);
        AssertTrue(report.Summary.Contains("ResponseSanitizer"), "Doit prouver que ResponseSanitizer a modifié la réponse brute.");
        AssertTrue(report.DetectedAnomalies.Any(a => a.Contains("prompt natif du Modelfile")), "Doit signaler l'utilisation du prompt natif.");
    }

    private static void TestDiagnosticAnalyzerAnomalies()
    {
        var tc = new TestCase
        {
            Id = "DIAG-2", Category = "Fidélité au sens", Mode = CorrectionMode.Corriger,
            Input = "Merci de contacter Jocelyn demain.",
            ExpectedOutput = "Merci de contacter Jocelyn dès demain."
        };
        var res = TestEvaluator.Evaluate(tc, "Merci de contacter Joc-elyn.", 400);
        var report = DiagnosticAnalyzer.Analyze(tc, res, "SYSTEM", "Merci de contacter Joc-elyn.", "Merci de contacter Joc-elyn.", "Merci de contacter Joc-elyn.", true);
        AssertTrue(report.DetectedAnomalies.Any(a => a.Contains("Jocelyn")), "Doit signaler l'entité sensible altérée.");
        AssertTrue(report.DetectedAnomalies.Any(a => a.Contains("Suppression") || a.Contains("Écart lexical")), "Doit signaler les mots supprimés ou modifiés.");
        AssertTrue(report.DetectedAnomalies.Any(a => a.Contains("SQLite")), "Doit signaler l'injection SQLite.");
    }

    private static async Task RunDiagCasesAsync()
    {
        string[] targetIds = ["FID-005", "ORTH-002", "ACC-005", "GRAM-016"];
        var allCases = TestCaseRepository.LoadAll();
        var targets = targetIds.Select(id => allCases.First(c => c.Id == id)).ToList();

        string tempDb = NewTempDbPath();
        try
        {
            var learningDb = new LearningDatabaseService(tempDb);
            foreach (var tc in targets)
            {
                learningDb.SaveValidatedExample(tc.Mode, tc.Input, tc.ExpectedOutput);
            }

            using var ollama = new OllamaService();
            var settings = new AppSettings();

            Console.WriteLine("=== DIAGNOSTIC COMPARATIF : SANS vs AVEC EXEMPLES SQLITE TEMPORAIRES ===");
            foreach (var tc in targets)
            {
                // 1. SANS SQLite
                var traceNoSql = await ollama.ProcessTextWithTraceAsync(tc.Input, tc.Mode, settings, relevantExamples: null);
                var evalNoSql = TestEvaluator.Evaluate(tc, traceNoSql.FinalText, traceNoSql.Elapsed.TotalMilliseconds);
                evalNoSql.SqliteExamplesCount = 0;
                var diagNoSql = DiagnosticAnalyzer.Analyze(tc, evalNoSql, traceNoSql.SystemPromptSent, traceNoSql.RawResponse, traceNoSql.SanitizedResponse, traceNoSql.FinalText, false);

                // 2. AVEC SQLite temporaire
                var matches = learningDb.FindRelevantExamples(tc.Mode, tc.Input, maxResults: 3);
                var traceSql = await ollama.ProcessTextWithTraceAsync(tc.Input, tc.Mode, settings, relevantExamples: matches);
                var evalSql = TestEvaluator.Evaluate(tc, traceSql.FinalText, traceSql.Elapsed.TotalMilliseconds);
                evalSql.SqliteExamplesCount = matches.Count;
                var diagSql = DiagnosticAnalyzer.Analyze(tc, evalSql, traceSql.SystemPromptSent, traceSql.RawResponse, traceSql.SanitizedResponse, traceSql.FinalText, matches.Count > 0);

                Console.WriteLine();
                Console.WriteLine($"[{tc.Id}] {tc.Category}");
                Console.WriteLine($"  Entrée        : {tc.Input}");
                Console.WriteLine($"  Attendu       : {tc.ExpectedOutput}");
                Console.WriteLine($"  SANS SQLite   : [{evalNoSql.StatusLabel}] ({traceNoSql.Elapsed.TotalMilliseconds:F0} ms) -> {traceNoSql.FinalText}");
                Console.WriteLine($"                  Preuve : {diagNoSql.Summary}");
                Console.WriteLine($"  AVEC SQLite   : [{evalSql.StatusLabel}] ({traceSql.Elapsed.TotalMilliseconds:F0} ms, {matches.Count} ex.) -> {traceSql.FinalText}");
                Console.WriteLine($"                  Preuve : {diagSql.Summary}");
            }
        }
        finally
        {
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> syncHandler)
        {
            _handler = (req, _) => Task.FromResult(syncHandler(req));
        }

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> asyncHandler)
        {
            _handler = asyncHandler;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _handler(request, cancellationToken);
    }

    private static void CaptureScreenshots(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        Exception? threadEx = null;

        var thread = new Thread(() =>
        {
            try
            {
                var app = new System.Windows.Application();
                app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/CorrecteurFR-Jocelyn;component/Themes/LightTheme.xaml", UriKind.Absolute)
                });
                app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/CorrecteurFR-Jocelyn;component/Themes/SharedStyles.xaml", UriKind.Absolute)
                });

                void SetTheme(AppTheme theme)
                {
                    string file = theme == AppTheme.Sombre ? "DarkTheme.xaml" : "LightTheme.xaml";
                    app.Resources.MergedDictionaries[0] = new System.Windows.ResourceDictionary
                    {
                        Source = new Uri($"pack://application:,,,/CorrecteurFR-Jocelyn;component/Themes/{file}", UriKind.Absolute)
                    };
                }

                using var ollama = new OllamaService();
                var settingsSvc = new SettingsService(Path.Combine(outputDir, "_tmp_settings.json"));
                var historySvc = new HistoryService(Path.Combine(outputDir, "_tmp_history.json"));
                string tempLearningPath = Path.Combine(outputDir, "_tmp_learning.db");
                if (File.Exists(tempLearningPath)) File.Delete(tempLearningPath);
                var learningSvc = new LearningDatabaseService(tempLearningPath);

                learningSvc.SaveValidatedExample(
                    CorrectionMode.Corriger,
                    "Bonjour, nous avons recu votre documents et nous allons faire le necessaire.",
                    "Bonjour, nous avons reçu vos documents et nous allons faire le nécessaire.");
                learningSvc.SaveValidatedExample(
                    CorrectionMode.Professionnel,
                    "bonjour, on a recu vos papier, on va regarder et on vous repond",
                    "Bonjour,\n\nNous avons bien reçu vos documents.\nNous allons les examiner et vous apporter une réponse.\n\nCordialement.");

                using var omniRoute = new OmniRouteService();
                var credSvc = new SecureCredentialService(Path.Combine(outputDir, "_tmp_omniroute.secret"));

                using var vm = new CorrecteurFRJocelyn.ViewModels.MainViewModel(
                    ollama,
                    omniRoute,
                    credSvc,
                    settingsSvc,
                    historySvc,
                    learningSvc,
                    SetTheme,
                    _ => false,
                    _ => null,
                    (_, _) => { },
                    (_, _) => { },
                    _ => { },
                    _ => { },
                    _ => { });

                vm.OriginalText = "Bonjour, nous avons recu votre documents\r\net nous allons faire le necessaire.";
                vm.CorrectedText = "Bonjour, nous avons reçu vos documents\r\net nous allons faire le nécessaire.";
                vm.StatusMessage = "Corriger terminé (1 exemple mémorisé réutilisé).";
                vm.DurationText = "Durée : 0,68 s";

                var mainWin = new CorrecteurFRJocelyn.Views.MainWindow(vm);

                SetTheme(AppTheme.Clair);
                SaveVisual(mainWin, Path.Combine(outputDir, "theme-clair.png"), 1260, 780);

                SetTheme(AppTheme.Sombre);
                SaveVisual(mainWin, Path.Combine(outputDir, "theme-sombre.png"), 1260, 780);

                // Tableau de bord Tests IA (clair et sombre) avec un rapport chargé si présent
                string tempReportsDir = Path.Combine(outputDir, "_tmp_reports");
                var testHistSvc = new TestHistoryService(tempReportsDir);
                using var dashVm = new CorrecteurFRJocelyn.ViewModels.TestsDashboardViewModel(
                    ollama,
                    new AppSettings(),
                    testHistSvc,
                    (_, _) => null);

                string sampleJson = Path.Combine(Directory.GetParent(outputDir)?.FullName ?? outputDir, "reports", "rapport_exemple.json");
                if (File.Exists(sampleJson))
                {
                    var sampleReport = System.Text.Json.JsonSerializer.Deserialize<TestRunReport>(
                        File.ReadAllText(sampleJson),
                        new System.Text.Json.JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true,
                            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
                        });
                    if (sampleReport is not null)
                    {
                        dashVm.LoadReport(sampleReport);
                    }
                }

                var dashWin = new CorrecteurFRJocelyn.Views.TestsDashboardWindow(dashVm);
                SaveVisual(dashWin, Path.Combine(outputDir, "tests-ia-sombre.png"), 1180, 760);

                SetTheme(AppTheme.Clair);
                SaveVisual(dashWin, Path.Combine(outputDir, "tests-ia-clair.png"), 1180, 760);

                // Fenêtre de diagnostic technique (clair et sombre)
                var diagSample = dashVm.SelectedResult ?? new TestCaseResult
                {
                    Id = "FID-005",
                    Category = "Fidélité au sens",
                    Mode = CorrectionMode.Corriger,
                    Input = "Merci de contacter Jocelyn au 06 12 34 56 78 des que possible.",
                    ExpectedOutput = "Merci de contacter Jocelyn au 06 12 34 56 78 dès que possible.",
                    ActualOutput = "Merci de contacter Jocelyn au 06 12 34 56 78 dès que possible.",
                    RawOllamaResponse = "Merci de contacter Jocelyn au 06 12 34 56 78 dès que possible.",
                    SanitizedResponse = "Merci de contacter Jocelyn au 06 12 34 56 78 dès que possible.",
                    Status = TestOutcomeStatus.Reussi,
                    DurationMs = 540,
                    DiagnosticSummary = "Test réussi. Aucune anomalie détectée entre le texte attendu et la réponse finale.",
                    DetectedAnomalies =
                    [
                        "[Pipeline] Aucun prompt système de surcharge transmis — prompt natif du Modelfile utilisé.",
                        "[Étape Sanitizer] Aucune modification introduite par ResponseSanitizer."
                    ]
                };
                var diagWin = new CorrecteurFRJocelyn.Views.TestDiagnosticWindow(diagSample);
                SaveVisual(diagWin, Path.Combine(outputDir, "diagnostic-clair.png"), 980, 740);

                SetTheme(AppTheme.Sombre);
                SaveVisual(diagWin, Path.Combine(outputDir, "diagnostic-sombre.png"), 980, 740);
            }
            catch (Exception ex)
            {
                threadEx = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (threadEx is not null)
        {
            throw threadEx;
        }

        Console.WriteLine($"Captures enregistrées dans : {outputDir}");
    }

    private static void SaveVisual(System.Windows.Window window, string path, double width, double height)
    {
        window.Show();
        window.Width = width;
        window.Height = height;
        window.UpdateLayout();

        // Laisse le dispatcher WPF terminer les liaisons et le rendu initial
        window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);

        if (window.Content is System.Windows.FrameworkElement content)
        {
            double cw = content.ActualWidth > 0 ? content.ActualWidth : width;
            double ch = content.ActualHeight > 0 ? content.ActualHeight : height;
            double scale = Math.Min(width / cw, height / ch);
            double drawW = cw * scale;
            double drawH = ch * scale;
            var dv = new System.Windows.Media.DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                if (window.Background is not null)
                {
                    dc.DrawRectangle(window.Background, null, new System.Windows.Rect(0, 0, width, height));
                }
                dc.DrawRectangle(new System.Windows.Media.VisualBrush(content), null,
                    new System.Windows.Rect(0, 0, drawW, drawH));
            }
            rtb.Render(dv);
        }
        else
        {
            rtb.Render(window);
        }

        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var fs = File.Open(path, FileMode.Create);
        encoder.Save(fs);
    }
}
