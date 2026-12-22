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
        AssertEqual(1, messages.Count, "Corriger doit envoyer uniquement le message utilisateur.");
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

                using var vm = new CorrecteurFRJocelyn.ViewModels.MainViewModel(
                    ollama,
                    settingsSvc,
                    historySvc,
                    SetTheme,
                    _ => false,
                    _ => null,
                    (_, _) => { },
                    (_, _) => { },
                    _ => { });

                vm.OriginalText = "Bonjour, nous avons recu votre documents\r\net nous allons faire le necessaire.";
                vm.CorrectedText = "Bonjour, nous avons reçu vos documents\r\net nous allons faire le nécessaire.";
                vm.StatusMessage = "Corriger terminé avec succès.";
                vm.DurationText = "Durée : 0,68 s";

                var mainWin = new CorrecteurFRJocelyn.Views.MainWindow(vm);

                SetTheme(AppTheme.Clair);
                SaveVisual(mainWin, Path.Combine(outputDir, "theme-clair.png"), 1260, 780);

                SetTheme(AppTheme.Sombre);
                SaveVisual(mainWin, Path.Combine(outputDir, "theme-sombre.png"), 1260, 780);

                // Paramètres en thème sombre
                var settingsVm = new CorrecteurFRJocelyn.ViewModels.SettingsViewModel(new AppSettings { Theme = AppTheme.Sombre });
                var settingsWin = new CorrecteurFRJocelyn.Views.SettingsWindow(settingsVm);
                SaveVisual(settingsWin, Path.Combine(outputDir, "parametres-sombre.png"), 540, 610);

                SetTheme(AppTheme.Clair);
                SaveVisual(settingsWin, Path.Combine(outputDir, "parametres-clair.png"), 540, 610);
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
