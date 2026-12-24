namespace Nvm.Routes;

public sealed record RouteInsertionPlan(
    int[][] Routes,
    int Previous,
    int Next,
    bool OldEdgeRemains,
    bool NewEdgeExisted
);

public readonly record struct RouteInsertionCandidate(int Route, int After, int Next);

public static class RouteInsertion
{
    // Guard a stale selection after a teleport. Long segments still allow insertions along their length.
    public static bool RemoteFromSegment(GraphPoint a, GraphPoint b, float x, float y, float z)
    {
        double dx = b.X - a.X,
            dy = b.Y - a.Y,
            dz = b.Z - a.Z,
            length2 = dx * dx + dy * dy + dz * dz;
        double t = Math.Clamp(
            ((x - a.X) * dx + (y - a.Y) * dy + (z - a.Z) * dz) / Math.Max(1, length2),
            0,
            1
        );
        return Math.Pow(x - a.X - t * dx, 2) + Math.Pow(y - a.Y - t * dy, 2) + Math.Pow(z - a.Z - t * dz, 2)
            > Math.Max(1024 * 1024, length2 * 4);
    }

    // A quick click just below a ladder top can select the penultimate marker.
    // Continue past a free endpoint when inserting before it would cause a sharp reversal.
    public static bool BeyondEnd(GraphPoint start, GraphPoint end, float x, float y, float z)
    {
        double dx = x - start.X,
            dy = y - start.Y,
            dz = z - start.Z;
        double len = dx * dx + dy * dy + dz * dz;
        if (len < 1)
            return false;
        double t = ((end.X - start.X) * dx + (end.Y - start.Y) * dy + (end.Z - start.Z) * dz) / len;
        if (t <= 0 || t >= 1 || (1 - t) * Math.Sqrt(len) < 24)
            return false;
        // A turn of at least 135 degrees back to the old endpoint is an overshoot,
        // even when a long or curved approach misses the narrow segment tolerance.
        double back2 = Math.Pow(end.X - x, 2) + Math.Pow(end.Y - y, 2) + Math.Pow(end.Z - z, 2);
        double ax = end.X - start.X,
            ay = end.Y - start.Y,
            az = end.Z - start.Z;
        double forward = ax * (x - end.X) + ay * (y - end.Y) + az * (z - end.Z);
        bool continues = forward > 0 && forward * forward >= .36 * (ax * ax + ay * ay + az * az) * back2;
        return continues && (1 - t) * (1 - t) * len >= .5 * back2
            || Math.Pow(start.X + t * dx - end.X, 2)
                + Math.Pow(start.Y + t * dy - end.Y, 2)
                + Math.Pow(start.Z + t * dz - end.Z, 2)
                <= 32 * 32;
    }

    public static bool WouldLoop(int[][] edges, int from, int to)
    {
        var todo = new Stack<int>();
        var seen = new HashSet<int>();
        todo.Push(to);
        while (todo.TryPop(out int node))
        {
            if (node == from)
                return true;
            if (seen.Add(node))
                foreach (int child in edges[node])
                    todo.Push(child);
        }
        return false;
    }

    public static bool ClosedWithExit(bool closed, int endpoint, IEnumerable<List<int>> paths)
    {
        if (!closed)
            return false;
        foreach (var path in paths)
        {
            int i = path.IndexOf(endpoint);
            if (i >= 0 && i + 1 < path.Count)
                return true;
        }
        return false;
    }

    public const int MergeWindowMs = 3000;

    public static bool ShouldMerge(int selected, int destination, bool closed, bool inserting, int count) =>
        selected >= 0 && destination >= 0 && selected != destination && !closed && !inserting && count > 0;

    public static bool CanCancel(long elapsed, int aimed, int merged, string current, string expected) =>
        elapsed >= 0 && elapsed <= MergeWindowMs && aimed == merged && current == expected;

    public static (int Route, int After) PickAnchor(int[][] paths, int selected, int aimed)
    {
        if (aimed < 0)
            return (-1, -1);
        if (
            selected >= 0
            && selected < paths.Length
            && Array.IndexOf(paths[selected], aimed) is int index
            && index >= 0
        )
            return (selected, index);
        for (int i = 0; i < paths.Length; i++)
        {
            int at = Array.IndexOf(paths[i], aimed);
            if (at >= 0)
                return (i, at);
        }
        return (-1, -1);
    }

    public static RouteInsertionCandidate[] Continuations(int[][] routes, int endpoint) =>
        Candidates(routes, endpoint);

    public static RouteInsertionCandidate[] Candidates(int[][] routes, int aimed, int preferred = -1)
    {
        var matches = routes
            .SelectMany(
                (route, index) =>
                    Enumerable
                        .Range(0, Math.Max(0, route.Length - 1))
                        .Where(i => route[i] == aimed)
                        .Select(i => new RouteInsertionCandidate(index, i, route[i + 1]))
            )
            .ToArray();
        var selected = matches.Where(c => c.Route == preferred).ToArray();
        return selected.Length > 0 ? selected : matches;
    }

    public static RouteInsertionPlan Plan(int[][] routes, int selected, int after, int point)
    {
        if (
            selected < 0
            || selected >= routes.Length
            || after < 0
            || after >= routes[selected].Length - 1
            || point < 0
        )
            throw new ArgumentException("Choose a point with a successor on the selected route.");
        int previous = routes[selected][after],
            next = routes[selected][after + 1];
        if (point == previous || point == next)
            throw new ArgumentException("The inserted point must differ from its neighbors.");
        bool HasEdge(int[][] paths, int from, int to) =>
            paths.Any(path => path.Zip(path.Skip(1)).Any(pair => pair.First == from && pair.Second == to));
        bool existed = HasEdge(routes, previous, point);
        var updated = routes.Select(route => route.ToArray()).ToArray();
        var changed = updated[selected].ToList();
        changed.Insert(after + 1, point);
        updated[selected] = changed.ToArray();
        return new(updated, previous, next, HasEdge(updated, previous, next), existed);
    }

    public static (int From, int To, double Percent)[] Weights(
        IEnumerable<(int From, int To, double Percent)> original,
        RouteInsertionPlan plan,
        int inserted,
        bool continuationExisted
    )
    {
        var result = original.ToList();
        if (plan.OldEdgeRemains)
        {
            if (!plan.NewEdgeExisted)
                result.RemoveAll(w => w.From == plan.Previous);
        }
        else
        {
            var transferred = result
                .Where(w => w.From == plan.Previous)
                .Select(w => (From: w.From, To: w.To == plan.Next ? inserted : w.To, Percent: w.Percent))
                .GroupBy(w => w.To)
                .Select(g => (From: plan.Previous, To: g.Key, Percent: g.Sum(w => w.Percent)))
                .ToArray();
            result.RemoveAll(w => w.From == plan.Previous);
            result.AddRange(transferred);
        }
        if (!continuationExisted)
            result.RemoveAll(w => w.From == inserted);
        return result.ToArray();
    }
}
