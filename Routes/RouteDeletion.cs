#nullable enable
namespace Nvm.Routes;

public sealed record RouteDeletionPlan(
    int[][] Routes,
    int[][] Connections,
    int[] KeptPoints,
    int[] ChangedSources
);

public sealed record RouteCutSegment(int SourceRoute, int[] Points, bool KeepsOriginalEnd);

public sealed record RouteCutPlan(RouteCutSegment[] Segments, int[] KeptPoints, int[] ChangedSources);

public static class RouteDeletion
{
    public static RouteCutPlan Disconnect(RouteGraph graph, int[][] routes, int node)
    {
        if (node < 0 || node >= graph.Points.Length)
            throw new ArgumentOutOfRangeException(nameof(node));
        var kept = Enumerable.Range(0, graph.Points.Length).Where(i => i != node).ToArray();
        var remap = kept.Select((old, index) => (old, index)).ToDictionary(p => p.old, p => p.index);
        var segments = new List<RouteCutSegment>();
        for (int source = 0; source < routes.Length; source++)
        {
            var part = new List<int>();
            void Flush(bool end)
            {
                if (part.Count > 0)
                {
                    segments.Add(new(source, part.ToArray(), end));
                    part.Clear();
                }
            }
            foreach (int point in routes[source])
            {
                if (point == node)
                    Flush(false);
                else
                    part.Add(remap[point]);
            }
            Flush(true);
        }
        _ = new RouteGraph(kept.Select(i => graph.Points[i]).ToArray(), segments.Select(s => s.Points));
        return new(segments.ToArray(), kept, graph.Previous[node].Where(i => i != node).ToArray());
    }

    public static RouteDeletionPlan Plan(RouteGraph graph, int[][] routes, int node, bool[]? closed = null)
    {
        if (node < 0 || node >= graph.Points.Length)
            throw new ArgumentOutOfRangeException(nameof(node));
        var kept = Enumerable.Range(0, graph.Points.Length).Where(i => i != node).ToArray();
        var remap = kept.Select((old, index) => (old, index)).ToDictionary(p => p.old, p => p.index);
        int[] Clean(int[] route)
        {
            var result = new List<int>();
            foreach (int i in route.Where(i => i != node))
            {
                if (result.Count == 0 || result[^1] != remap[i])
                    result.Add(remap[i]);
            }
            return result.ToArray();
        }
        var paths = routes.Select(Clean).ToArray();
        var edges = kept.ToDictionary(i => i, i => graph.Next[i].Where(to => to != node).ToHashSet());
        // Only detach a single closed branch ending inside one through path.
        // Keep the existing contraction rules for splits, crossings and fragments.
        int detach = -1;
        if (
            closed?.Length == routes.Length
            && graph.Previous[node].Length == 2
            && graph.Next[node].Length == 1
        )
        {
            var hits = routes.Select((path, i) => (path, i)).Where(r => r.path.Contains(node)).ToArray();
            if (
                hits.Length == 2
                && hits.All(r => Array.IndexOf(r.path, node) == Array.LastIndexOf(r.path, node))
            )
            {
                foreach (var (path, i) in hits)
                {
                    if (!closed[i] || path.Length < 2 || path[^1] != node)
                        continue;
                    var other = hits.First(r => r.i != i).path;
                    int at = Array.IndexOf(other, node);
                    if (at > 0 && at < other.Length - 1)
                        detach = path[^2];
                }
            }
        }
        foreach (int from in kept.Where(i => i != detach && graph.Next[i].Contains(node)))
        foreach (int to in graph.Next[node])
            if (to != from && to != node)
                edges[from].Add(to);
        var existing = new HashSet<(int From, int To)>();
        foreach (var path in paths)
            for (int i = 1; i < path.Length; i++)
                existing.Add((path[i - 1], path[i]));
        var connections = new List<int[]>();
        foreach (int from in kept)
        foreach (int to in edges[from].OrderBy(i => i))
            if (existing.Add((remap[from], remap[to])))
                connections.Add(new[] { remap[from], remap[to] });
        var changed = kept.Where(i => !graph.Next[i].ToHashSet().SetEquals(edges[i])).ToArray();
        // Validate the contracted topology before the editor touches its file.
        _ = new RouteGraph(kept.Select(i => graph.Points[i]).ToArray(), paths.Concat(connections));
        return new(paths, connections.ToArray(), kept, changed);
    }
}

// Keep the node index stable. A detached waypoint is still a live route start.
public static class RouteDetach
{
    public static int[] Without(IReadOnlyList<int> path, int point)
    {
        var result = new List<int>();
        foreach (int n in path)
            if (n != point && (result.Count == 0 || result[^1] != n))
                result.Add(n);
        return result.ToArray();
    }

    public static int RestoreIndex(IReadOnlyList<int> path, int? previous, int? next)
    {
        int match = -1;
        for (int i = 0; i <= path.Count; i++)
        {
            if (
                (previous.HasValue ? i > 0 && path[i - 1] == previous : i == 0)
                && (next.HasValue ? i < path.Count && path[i] == next : i == path.Count)
            )
            {
                if (match >= 0)
                    return -1;
                match = i;
            }
        }
        return match;
    }
}
