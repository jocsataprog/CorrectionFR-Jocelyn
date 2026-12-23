using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

/// <summary>
/// Service de persistance locale SQLite (via winsqlite3.dll intégré à Windows 10/11)
/// pour l'apprentissage semi-automatique séparé par mode.
/// Aucune dépendance externe, 100 % local.
/// </summary>
public sealed partial class LearningDatabaseService
{
    private const int SQLITE_OK = 0;
    private const int SQLITE_ROW = 100;
    private const int SQLITE_DONE = 101;
    private const int SQLITE_OPEN_READWRITE = 0x00000002;
    private const int SQLITE_OPEN_CREATE = 0x00000004;
    private static readonly IntPtr SQLITE_TRANSIENT = new(-1);

    private readonly object _syncLock = new();

    public string DatabaseFilePath { get; }

    public LearningDatabaseService(string? customDatabasePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customDatabasePath))
        {
            DatabaseFilePath = customDatabasePath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            DatabaseFilePath = Path.Combine(appData, "CorrecteurFR-Jocelyn", "learning.db");
        }

        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        lock (_syncLock)
        {
            string? directory = Path.GetDirectoryName(DatabaseFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using var db = OpenConnection();
            ExecSql(db, """
                CREATE TABLE IF NOT EXISTS learning_examples (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    mode TEXT NOT NULL,
                    original_text TEXT NOT NULL,
                    validated_text TEXT NOT NULL,
                    created_at TEXT NOT NULL,
                    updated_at TEXT NOT NULL,
                    usage_count INTEGER NOT NULL DEFAULT 0
                );
                CREATE INDEX IF NOT EXISTS idx_learning_mode ON learning_examples(mode);
                """);
        }
    }

    public LearningExample SaveValidatedExample(CorrectionMode mode, string originalText, string validatedText)
    {
        if (string.IsNullOrWhiteSpace(originalText))
        {
            throw new ArgumentException("Le texte original ne peut pas être vide.", nameof(originalText));
        }

        if (string.IsNullOrWhiteSpace(validatedText))
        {
            throw new ArgumentException("Le texte validé ne peut pas être vide.", nameof(validatedText));
        }

        string cleanOriginal = NormalizeLineEndings(originalText).Trim();
        string cleanValidated = NormalizeLineEndings(validatedText).Trim();
        string nowIso = DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture);

        lock (_syncLock)
        {
            using var db = OpenConnection();

            // Si un exemple identique (même mode + même texte original normalisé) existe déjà, on le met à jour.
            long? existingId = FindExactOriginalId(db, mode, cleanOriginal);
            if (existingId.HasValue)
            {
                using (var updateStmt = Prepare(db, """
                    UPDATE learning_examples
                    SET validated_text = ?1, updated_at = ?2
                    WHERE id = ?3;
                    """))
                {
                    BindText(updateStmt, 1, cleanValidated);
                    BindText(updateStmt, 2, nowIso);
                    BindInt64(updateStmt, 3, existingId.Value);
                    StepDone(db, updateStmt);
                }

                return GetByIdCore(db, existingId.Value)!;
            }

            long newId;
            using (var insertStmt = Prepare(db, """
                INSERT INTO learning_examples (mode, original_text, validated_text, created_at, updated_at, usage_count)
                VALUES (?1, ?2, ?3, ?4, ?5, 0);
                """))
            {
                BindText(insertStmt, 1, mode.ToString());
                BindText(insertStmt, 2, cleanOriginal);
                BindText(insertStmt, 3, cleanValidated);
                BindText(insertStmt, 4, nowIso);
                BindText(insertStmt, 5, nowIso);
                StepDone(db, insertStmt);
                newId = NativeMethods.sqlite3_last_insert_rowid(db.Handle);
            }

            return GetByIdCore(db, newId)!;
        }
    }

    public List<LearningExample> GetAll(CorrectionMode? modeFilter = null, string? searchText = null)
    {
        lock (_syncLock)
        {
            using var db = OpenConnection();
            var results = new List<LearningExample>();

            string sql = modeFilter.HasValue
                ? """
                  SELECT id, mode, original_text, validated_text, created_at, updated_at, usage_count
                  FROM learning_examples
                  WHERE mode = ?1
                  ORDER BY updated_at DESC, id DESC;
                  """
                : """
                  SELECT id, mode, original_text, validated_text, created_at, updated_at, usage_count
                  FROM learning_examples
                  ORDER BY updated_at DESC, id DESC;
                  """;

            using var stmt = Prepare(db, sql);
            if (modeFilter.HasValue)
            {
                BindText(stmt, 1, modeFilter.Value.ToString());
            }

            while (NativeMethods.sqlite3_step(stmt.Handle) == SQLITE_ROW)
            {
                var entry = ReadRow(stmt);
                if (!string.IsNullOrWhiteSpace(searchText))
                {
                    string query = NormalizeForComparison(searchText);
                    bool matches =
                        NormalizeForComparison(entry.OriginalText).Contains(query, StringComparison.Ordinal) ||
                        NormalizeForComparison(entry.ValidatedText).Contains(query, StringComparison.Ordinal);
                    if (!matches)
                    {
                        continue;
                    }
                }

                results.Add(entry);
            }

            return results;
        }
    }

    public bool Update(long id, CorrectionMode mode, string originalText, string validatedText)
    {
        if (string.IsNullOrWhiteSpace(originalText) || string.IsNullOrWhiteSpace(validatedText))
        {
            return false;
        }

        string cleanOriginal = NormalizeLineEndings(originalText).Trim();
        string cleanValidated = NormalizeLineEndings(validatedText).Trim();
        string nowIso = DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture);

        lock (_syncLock)
        {
            using var db = OpenConnection();
            using var stmt = Prepare(db, """
                UPDATE learning_examples
                SET mode = ?1, original_text = ?2, validated_text = ?3, updated_at = ?4
                WHERE id = ?5;
                """);

            BindText(stmt, 1, mode.ToString());
            BindText(stmt, 2, cleanOriginal);
            BindText(stmt, 3, cleanValidated);
            BindText(stmt, 4, nowIso);
            BindInt64(stmt, 5, id);
            StepDone(db, stmt);

            return NativeMethods.sqlite3_changes(db.Handle) > 0;
        }
    }

    public bool Delete(long id)
    {
        lock (_syncLock)
        {
            using var db = OpenConnection();
            using var stmt = Prepare(db, "DELETE FROM learning_examples WHERE id = ?1;");
            BindInt64(stmt, 1, id);
            StepDone(db, stmt);

            return NativeMethods.sqlite3_changes(db.Handle) > 0;
        }
    }

    public int GetCount(CorrectionMode? modeFilter = null)
    {
        lock (_syncLock)
        {
            using var db = OpenConnection();
            string sql = modeFilter.HasValue
                ? "SELECT COUNT(*) FROM learning_examples WHERE mode = ?1;"
                : "SELECT COUNT(*) FROM learning_examples;";

            using var stmt = Prepare(db, sql);
            if (modeFilter.HasValue)
            {
                BindText(stmt, 1, modeFilter.Value.ToString());
            }

            return NativeMethods.sqlite3_step(stmt.Handle) == SQLITE_ROW
                ? (int)NativeMethods.sqlite3_column_int64(stmt.Handle, 0)
                : 0;
        }
    }

    /// <summary>
    /// Recherche les exemples validés les plus pertinents UNIQUEMENT dans le mode demandé.
    /// Une correction enregistrée dans un mode ne fuit jamais vers les deux autres modes.
    /// </summary>
    public List<LearningExample> FindRelevantExamples(CorrectionMode mode, string inputText, int maxResults = 4)
    {
        if (string.IsNullOrWhiteSpace(inputText) || maxResults <= 0)
        {
            return [];
        }

        var candidates = GetAll(mode);
        if (candidates.Count == 0)
        {
            return [];
        }

        string normalizedInput = NormalizeForComparison(inputText);
        var inputTokens = ExtractTokens(normalizedInput);
        var inputBigrams = ExtractBigrams(normalizedInput);

        var scored = new List<(LearningExample Example, double Score)>(candidates.Count);

        foreach (var candidate in candidates)
        {
            string normalizedCandidate = NormalizeForComparison(candidate.OriginalText);
            double score = ComputeSimilarity(normalizedInput, inputTokens, inputBigrams, normalizedCandidate);
            if (score >= 0.16)
            {
                scored.Add((candidate, score));
            }
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Example.UpdatedAt)
            .Take(maxResults)
            .Select(x => x.Example)
            .ToList();
    }

    public void IncrementUsage(IEnumerable<long> ids)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
        {
            return;
        }

        lock (_syncLock)
        {
            using var db = OpenConnection();
            using var stmt = Prepare(db, "UPDATE learning_examples SET usage_count = usage_count + 1 WHERE id = ?1;");
            foreach (long id in idList)
            {
                NativeMethods.sqlite3_reset(stmt.Handle);
                NativeMethods.sqlite3_clear_bindings(stmt.Handle);
                BindInt64(stmt, 1, id);
                StepDone(db, stmt);
            }
        }
    }

    private long? FindExactOriginalId(SqliteConnection db, CorrectionMode mode, string originalText)
    {
        string normalizedTarget = NormalizeForComparison(originalText);
        using var stmt = Prepare(db, "SELECT id, original_text FROM learning_examples WHERE mode = ?1;");
        BindText(stmt, 1, mode.ToString());

        while (NativeMethods.sqlite3_step(stmt.Handle) == SQLITE_ROW)
        {
            long id = NativeMethods.sqlite3_column_int64(stmt.Handle, 0);
            string existingText = ReadText(stmt, 1);
            if (string.Equals(NormalizeForComparison(existingText), normalizedTarget, StringComparison.Ordinal))
            {
                return id;
            }
        }

        return null;
    }

    private LearningExample? GetByIdCore(SqliteConnection db, long id)
    {
        using var stmt = Prepare(db, """
            SELECT id, mode, original_text, validated_text, created_at, updated_at, usage_count
            FROM learning_examples
            WHERE id = ?1;
            """);
        BindInt64(stmt, 1, id);

        return NativeMethods.sqlite3_step(stmt.Handle) == SQLITE_ROW ? ReadRow(stmt) : null;
    }

    private static LearningExample ReadRow(SqliteStatement stmt)
    {
        long id = NativeMethods.sqlite3_column_int64(stmt.Handle, 0);
        string modeRaw = ReadText(stmt, 1);
        string original = ReadText(stmt, 2);
        string validated = ReadText(stmt, 3);
        string createdRaw = ReadText(stmt, 4);
        string updatedRaw = ReadText(stmt, 5);
        int usageCount = (int)NativeMethods.sqlite3_column_int64(stmt.Handle, 6);

        Enum.TryParse<CorrectionMode>(modeRaw, ignoreCase: true, out var mode);
        DateTimeOffset.TryParse(createdRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var createdAt);
        DateTimeOffset.TryParse(updatedRaw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var updatedAt);

        return new LearningExample
        {
            Id = id,
            Mode = mode,
            OriginalText = original.Replace("\n", Environment.NewLine),
            ValidatedText = validated.Replace("\n", Environment.NewLine),
            CreatedAt = createdAt == default ? DateTimeOffset.Now : createdAt,
            UpdatedAt = updatedAt == default ? DateTimeOffset.Now : updatedAt,
            UsageCount = usageCount
        };
    }

    private static double ComputeSimilarity(
        string normalizedInput,
        HashSet<string> inputTokens,
        HashSet<string> inputBigrams,
        string normalizedCandidate)
    {
        if (string.Equals(normalizedInput, normalizedCandidate, StringComparison.Ordinal))
        {
            return 1.0;
        }

        if (normalizedInput.Contains(normalizedCandidate, StringComparison.Ordinal) ||
            normalizedCandidate.Contains(normalizedInput, StringComparison.Ordinal))
        {
            double lengthRatio = (double)Math.Min(normalizedInput.Length, normalizedCandidate.Length) /
                                 Math.Max(1, Math.Max(normalizedInput.Length, normalizedCandidate.Length));
            return Math.Max(0.55, 0.55 + 0.4 * lengthRatio);
        }

        var candidateTokens = ExtractTokens(normalizedCandidate);
        double tokenScore = 0;
        if (inputTokens.Count > 0 && candidateTokens.Count > 0)
        {
            int shared = inputTokens.Count(t => candidateTokens.Contains(t));
            int union = inputTokens.Count + candidateTokens.Count - shared;
            double jaccard = union > 0 ? (double)shared / union : 0;
            double coverage = (double)shared / Math.Min(inputTokens.Count, candidateTokens.Count);
            tokenScore = 0.6 * jaccard + 0.4 * coverage;
        }

        var candidateBigrams = ExtractBigrams(normalizedCandidate);
        double bigramScore = 0;
        if (inputBigrams.Count > 0 && candidateBigrams.Count > 0)
        {
            int shared = inputBigrams.Count(b => candidateBigrams.Contains(b));
            bigramScore = (2.0 * shared) / (inputBigrams.Count + candidateBigrams.Count);
        }

        return Math.Max(tokenScore, bigramScore * 0.9);
    }

    private static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n").Replace("\r", "\n");

    private static string NormalizeForComparison(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c == '’' ? '\'' : c);
            }
        }

        string folded = sb.ToString().Normalize(NormalizationForm.FormC);
        return WhitespaceRegex().Replace(folded, " ").Trim();
    }

    private static HashSet<string> ExtractTokens(string normalizedText)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in WordRegex().Matches(normalizedText))
        {
            if (match.Value.Length >= 2)
            {
                set.Add(match.Value);
            }
        }
        return set;
    }

    private static HashSet<string> ExtractBigrams(string normalizedText)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (normalizedText.Length < 2)
        {
            return set;
        }

        for (int i = 0; i < normalizedText.Length - 1; i++)
        {
            set.Add(normalizedText.Substring(i, 2));
        }

        return set;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex WordRegex();

    private SqliteConnection OpenConnection()
    {
        byte[] utf8Path = ToNullTerminatedUtf8(DatabaseFilePath);
        int rc = NativeMethods.sqlite3_open_v2(utf8Path, out IntPtr dbHandle, SQLITE_OPEN_READWRITE | SQLITE_OPEN_CREATE, IntPtr.Zero);
        if (rc != SQLITE_OK)
        {
            string message = dbHandle != IntPtr.Zero ? GetErrorMessage(dbHandle) : $"Code SQLite {rc}";
            if (dbHandle != IntPtr.Zero)
            {
                NativeMethods.sqlite3_close(dbHandle);
            }
            throw new InvalidOperationException($"Impossible d'ouvrir la base SQLite locale : {message}");
        }

        return new SqliteConnection(dbHandle);
    }

    private static void ExecSql(SqliteConnection db, string sql)
    {
        byte[] utf8Sql = ToNullTerminatedUtf8(sql);
        int rc = NativeMethods.sqlite3_exec(db.Handle, utf8Sql, IntPtr.Zero, IntPtr.Zero, out IntPtr errPtr);
        if (rc != SQLITE_OK)
        {
            string error = errPtr != IntPtr.Zero ? Marshal.PtrToStringUTF8(errPtr) ?? $"Code {rc}" : GetErrorMessage(db.Handle);
            if (errPtr != IntPtr.Zero)
            {
                NativeMethods.sqlite3_free(errPtr);
            }
            throw new InvalidOperationException($"Erreur SQLite : {error}");
        }
    }

    private static SqliteStatement Prepare(SqliteConnection db, string sql)
    {
        byte[] utf8Sql = ToNullTerminatedUtf8(sql);
        int rc = NativeMethods.sqlite3_prepare_v2(db.Handle, utf8Sql, utf8Sql.Length - 1, out IntPtr stmtHandle, IntPtr.Zero);
        if (rc != SQLITE_OK)
        {
            throw new InvalidOperationException($"Erreur de préparation SQLite : {GetErrorMessage(db.Handle)}");
        }
        return new SqliteStatement(stmtHandle);
    }

    private static void BindText(SqliteStatement stmt, int index, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        int rc = NativeMethods.sqlite3_bind_text(stmt.Handle, index, bytes, bytes.Length, SQLITE_TRANSIENT);
        if (rc != SQLITE_OK)
        {
            throw new InvalidOperationException($"Erreur de liaison texte SQLite (code {rc}).");
        }
    }

    private static void BindInt64(SqliteStatement stmt, int index, long value)
    {
        int rc = NativeMethods.sqlite3_bind_int64(stmt.Handle, index, value);
        if (rc != SQLITE_OK)
        {
            throw new InvalidOperationException($"Erreur de liaison numérique SQLite (code {rc}).");
        }
    }

    private static void StepDone(SqliteConnection db, SqliteStatement stmt)
    {
        int rc = NativeMethods.sqlite3_step(stmt.Handle);
        if (rc != SQLITE_DONE)
        {
            throw new InvalidOperationException($"Erreur d'exécution SQLite : {GetErrorMessage(db.Handle)}");
        }
    }

    private static string ReadText(SqliteStatement stmt, int columnIndex)
    {
        IntPtr ptr = NativeMethods.sqlite3_column_text(stmt.Handle, columnIndex);
        return ptr == IntPtr.Zero ? string.Empty : Marshal.PtrToStringUTF8(ptr) ?? string.Empty;
    }

    private static string GetErrorMessage(IntPtr dbHandle)
    {
        IntPtr ptr = NativeMethods.sqlite3_errmsg(dbHandle);
        return ptr == IntPtr.Zero ? "Erreur inconnue" : Marshal.PtrToStringUTF8(ptr) ?? "Erreur inconnue";
    }

    private static byte[] ToNullTerminatedUtf8(string value)
    {
        int count = Encoding.UTF8.GetByteCount(value);
        byte[] buffer = new byte[count + 1];
        Encoding.UTF8.GetBytes(value, 0, value.Length, buffer, 0);
        buffer[count] = 0;
        return buffer;
    }

    private sealed class SqliteConnection(IntPtr handle) : IDisposable
    {
        public IntPtr Handle { get; private set; } = handle;

        public void Dispose()
        {
            if (Handle != IntPtr.Zero)
            {
                NativeMethods.sqlite3_close(Handle);
                Handle = IntPtr.Zero;
            }
        }
    }

    private sealed class SqliteStatement(IntPtr handle) : IDisposable
    {
        public IntPtr Handle { get; private set; } = handle;

        public void Dispose()
        {
            if (Handle != IntPtr.Zero)
            {
                NativeMethods.sqlite3_finalize(Handle);
                Handle = IntPtr.Zero;
            }
        }
    }

    private static class NativeMethods
    {
        private const string DllName = "winsqlite3.dll";

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_open_v2(byte[] filename, out IntPtr ppDb, int flags, IntPtr zVfs);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_close(IntPtr db);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr arg, out IntPtr errmsg);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern void sqlite3_free(IntPtr ptr);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_prepare_v2(IntPtr db, byte[] zSql, int nByte, out IntPtr ppStmt, IntPtr pzTail);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_finalize(IntPtr pStmt);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_reset(IntPtr pStmt);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_clear_bindings(IntPtr pStmt);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_step(IntPtr pStmt);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_bind_text(IntPtr pStmt, int index, byte[] val, int nLen, IntPtr destructor);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_bind_int64(IntPtr pStmt, int index, long val);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr sqlite3_column_text(IntPtr pStmt, int iCol);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern long sqlite3_column_int64(IntPtr pStmt, int iCol);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern long sqlite3_last_insert_rowid(IntPtr db);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern int sqlite3_changes(IntPtr db);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        internal static extern IntPtr sqlite3_errmsg(IntPtr db);
    }
}
