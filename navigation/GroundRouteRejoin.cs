using Nvm.Routes;

namespace BotNav;

public static class GroundRouteRejoin
{
    // Recovery only: a rise costs more than a drop, and both cost more than moving sideways.
    public static float LevelCost(float dx, float dy, float dz) =>
        dx * dx + dy * dy + (dz > 0 ? 16 : 6) * dz * dz;

    public static bool HighWalk(string movement, float rise, float seconds) =>
        movement == "walk" && rise >= 96 && seconds >= 4;

    public static IEnumerable<int> NearbyWalks(
        RouteGraph graph,
        GraphCursor cursor,
        float x,
        float y,
        float z
    )
    {
        // Stay within an uninterrupted stretch of walk markers. Don't cross a fork or action.
        var candidates = new List<(float Cost, int Node)>();
        foreach (bool forward in new[] { true, false })
        {
            int node = cursor.TargetIndex;
            for (int step = 0; step < GraphCursor.BackwardPointLimit; step++)
            {
                var path = forward ? graph.Next[node] : graph.Previous[node];
                if (path.Length != 1)
                    break;
                node = path[0];
                var p = graph.Points[node];
                if (
                    p.Movement != "walk"
                    || graph.Next[node].Length != 1
                    || graph.Previous[node].Length > 1
                    || !cursor.CanRejoin(node)
                )
                    break;
                float dx = p.X - x,
                    dy = p.Y - y,
                    dz = p.Z - z;
                if (Math.Abs(dz) <= 32 && dx * dx + dy * dy <= 384 * 384)
                    candidates.Add((LevelCost(dx, dy, dz), node));
            }
        }
        return candidates.OrderBy(c => c.Cost).Take(2).Select(c => c.Node);
    }

    public static int Select(RouteGraph graph, float x, float y, float z, Func<int, bool>? allowed = null)
    {
        int result = -1;
        double best = double.MaxValue;
        for (int i = 0; i < graph.Points.Length; i++)
        {
            var p = graph.Points[i];
            if (allowed != null && !allowed(i))
                continue;
            if (p.Movement != "walk" || graph.Next[i].Length == 0 || Math.Abs(p.Z - z) > 64)
                continue;
            double horizontal = Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2);
            if (horizontal > 768 * 768)
                continue;
            double distance = horizontal + 4 * Math.Pow(p.Z - z, 2);
            if (distance < best)
            {
                best = distance;
                result = i;
            }
        }
        return result;
    }
}
