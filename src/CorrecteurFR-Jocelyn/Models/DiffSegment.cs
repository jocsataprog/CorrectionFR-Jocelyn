namespace CorrecteurFRJocelyn.Models;

public enum DiffKind
{
    Unchanged,
    Added,
    Removed,
    Modified
}

public sealed record DiffSegment(string Text, DiffKind Kind, string? ReplacementText = null);

public sealed record DiffSummary(int AddedCount, int RemovedCount, int ModifiedCount)
{
    public bool HasDifferences => AddedCount > 0 || RemovedCount > 0 || ModifiedCount > 0;
}

public sealed record DiffResult(IReadOnlyList<DiffSegment> Segments, DiffSummary Summary);
