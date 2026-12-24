#nullable enable
namespace Nvm.Routes;

public readonly record struct RebasedInsertion(int After, int Next);

public static class RouteInsertionDeletion
{
    // Match RouteDeletion's compaction and duplicate collapse while retaining the exact selected occurrence.
    public static bool ShouldReopen(bool closed, int oldLast, int removed, int remainingExits) =>
        closed && oldLast == removed && remainingExits == 0;

    public static RebasedInsertion? Rebase(
        int[] before,
        int after,
        int removed,
        IReadOnlyDictionary<int, int> remap
    )
    {
        if (after < 0 || after >= before.Length)
            throw new ArgumentOutOfRangeException(nameof(after));
        var kept = new List<int>();
        int anchor = -1;
        for (int i = 0; i < before.Length; i++)
        {
            if (before[i] == removed)
                continue;
            if (!remap.TryGetValue(before[i], out int node))
                throw new ArgumentException("Missing surviving point mapping.");
            if (kept.Count == 0 || kept[^1] != node)
                kept.Add(node);
            if (i <= after)
                anchor = kept.Count - 1;
        }
        if (anchor < 0)
            return null;
        return new(anchor, anchor + 1 < kept.Count ? kept[anchor + 1] : -1);
    }
}
