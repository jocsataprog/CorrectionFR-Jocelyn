using System.Text.RegularExpressions;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Services;

public static partial class DiffService
{
    // Découpe en jetons : mots (incluant lettres accentuées, chiffres, apostrophes courbes/droites et traits d'union internes),
    // espaces/retours à la ligne, ou signes de ponctuation individuels.
    [GeneratedRegex(@"\r\n|\r|\n|[\p{L}\p{N}]+(?:['’\-][\p{L}\p{N}]+)*|[^\S\r\n]+|[^\p{L}\p{N}\s]")]
    private static partial Regex TokenRegex();

    public static IReadOnlyList<string> Tokenize(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
        var matches = TokenRegex().Matches(normalized);
        var tokens = new List<string>(matches.Count);
        foreach (Match match in matches)
        {
            tokens.Add(match.Value);
        }

        return tokens;
    }

    public static DiffResult Compare(string? originalText, string? correctedText)
    {
        var originalTokens = Tokenize(originalText ?? string.Empty);
        var correctedTokens = Tokenize(correctedText ?? string.Empty);

        var rawOps = ComputeLcsDiff(originalTokens, correctedTokens);
        var segments = MergeModifications(rawOps);

        int added = 0;
        int removed = 0;
        int modified = 0;

        foreach (var seg in segments)
        {
            if (IsWhitespaceOnly(seg.Text) && (seg.ReplacementText is null || IsWhitespaceOnly(seg.ReplacementText)))
            {
                continue;
            }

            switch (seg.Kind)
            {
                case DiffKind.Added:
                    added += CountSignificantTokens(seg.Text);
                    break;
                case DiffKind.Removed:
                    removed += CountSignificantTokens(seg.Text);
                    break;
                case DiffKind.Modified:
                    modified += Math.Max(1, Math.Max(CountSignificantTokens(seg.Text), CountSignificantTokens(seg.ReplacementText ?? string.Empty)));
                    break;
            }
        }

        return new DiffResult(segments, new DiffSummary(added, removed, modified));
    }

    private enum OpKind { Equal, Remove, Add }
    private readonly record struct DiffOp(OpKind Kind, string Token);

    private static List<DiffOp> ComputeLcsDiff(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        int n = a.Count;
        int m = b.Count;

        // Pour des textes très volumineux, optimisation préfixe/suffixe communs
        int prefix = 0;
        while (prefix < n && prefix < m && string.Equals(a[prefix], b[prefix], StringComparison.Ordinal))
        {
            prefix++;
        }

        int suffix = 0;
        while (suffix < n - prefix && suffix < m - prefix &&
               string.Equals(a[n - 1 - suffix], b[m - 1 - suffix], StringComparison.Ordinal))
        {
            suffix++;
        }

        var result = new List<DiffOp>(n + m);
        for (int i = 0; i < prefix; i++)
        {
            result.Add(new DiffOp(OpKind.Equal, a[i]));
        }

        int midN = n - prefix - suffix;
        int midM = m - prefix - suffix;

        if (midN > 0 || midM > 0)
        {
            // Table LCS sur la portion modifiée uniquement
            int[,] dp = new int[midN + 1, midM + 1];
            for (int i = midN - 1; i >= 0; i--)
            {
                for (int j = midM - 1; j >= 0; j--)
                {
                    if (string.Equals(a[prefix + i], b[prefix + j], StringComparison.Ordinal))
                    {
                        dp[i, j] = dp[i + 1, j + 1] + 1;
                    }
                    else
                    {
                        dp[i, j] = dp[i + 1, j] >= dp[i, j + 1] ? dp[i + 1, j] : dp[i, j + 1];
                    }
                }
            }

            int x = 0, y = 0;
            while (x < midN && y < midM)
            {
                if (string.Equals(a[prefix + x], b[prefix + y], StringComparison.Ordinal))
                {
                    result.Add(new DiffOp(OpKind.Equal, a[prefix + x]));
                    x++;
                    y++;
                }
                else if (dp[x + 1, y] >= dp[x, y + 1])
                {
                    result.Add(new DiffOp(OpKind.Remove, a[prefix + x]));
                    x++;
                }
                else
                {
                    result.Add(new DiffOp(OpKind.Add, b[prefix + y]));
                    y++;
                }
            }

            while (x < midN)
            {
                result.Add(new DiffOp(OpKind.Remove, a[prefix + x]));
                x++;
            }

            while (y < midM)
            {
                result.Add(new DiffOp(OpKind.Add, b[prefix + y]));
                y++;
            }
        }

        for (int i = 0; i < suffix; i++)
        {
            result.Add(new DiffOp(OpKind.Equal, a[n - suffix + i]));
        }

        return result;
    }

    private static List<DiffSegment> MergeModifications(List<DiffOp> ops)
    {
        var segments = new List<DiffSegment>();
        int i = 0;

        while (i < ops.Count)
        {
            if (ops[i].Kind == OpKind.Equal)
            {
                var start = i;
                while (i < ops.Count && ops[i].Kind == OpKind.Equal)
                {
                    i++;
                }

                string text = string.Concat(ops.GetRange(start, i - start).Select(o => o.Token));
                segments.Add(new DiffSegment(text, DiffKind.Unchanged));
                continue;
            }

            // Collecte d'un bloc consécutif Remove / Add
            var removedTokens = new List<string>();
            var addedTokens = new List<string>();
            while (i < ops.Count && ops[i].Kind != OpKind.Equal)
            {
                if (ops[i].Kind == OpKind.Remove)
                {
                    removedTokens.Add(ops[i].Token);
                }
                else
                {
                    addedTokens.Add(ops[i].Token);
                }
                i++;
            }

            string removedText = string.Concat(removedTokens);
            string addedText = string.Concat(addedTokens);

            bool hasRealRemoved = !IsWhitespaceOnly(removedText);
            bool hasRealAdded = !IsWhitespaceOnly(addedText);

            if (hasRealRemoved && hasRealAdded)
            {
                segments.Add(new DiffSegment(removedText, DiffKind.Modified, addedText));
            }
            else if (hasRealRemoved)
            {
                segments.Add(new DiffSegment(removedText, DiffKind.Removed));
            }
            else if (hasRealAdded)
            {
                segments.Add(new DiffSegment(addedText, DiffKind.Added));
            }
            else if (!string.IsNullOrEmpty(addedText))
            {
                segments.Add(new DiffSegment(addedText, DiffKind.Unchanged));
            }
        }

        return segments;
    }

    private static bool IsWhitespaceOnly(string text) => string.IsNullOrWhiteSpace(text);

    private static int CountSignificantTokens(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        int count = 0;
        foreach (var token in Tokenize(text))
        {
            if (!string.IsNullOrWhiteSpace(token))
            {
                count++;
            }
        }
        return count;
    }
}
