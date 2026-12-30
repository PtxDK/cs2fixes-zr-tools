using Nvm.Routes;

namespace BotNav;

public sealed class PositionJumpWatch
{
    private bool initialized;
    public (float X, float Y, float Z)? Previous { get; private set; }
    private float x,
        y,
        z,
        time;

    public bool Observe(float now, float px, float py, float pz)
    {
        float dt = now - time,
            dx = px - x,
            dy = py - y,
            dz = pz - z;
        bool jumped =
            initialized
            && dt > 0
            && dt <= 2
            && dx * dx + dy * dy + dz * dz > MathF.Pow(MathF.Max(256, 650 * dt), 2);
        Previous = initialized && dt > 0 && dt < .4f ? (x, y, z) : null;
        initialized = true;
        x = px;
        y = py;
        z = pz;
        time = now;
        return jumped;
    }
}

// Position jumps catch teleports. A physics fall can cross several stories
// without any one sample travelling far enough to count as a teleport.
public sealed class FallLandingWatch
{
    private float peak = float.NegativeInfinity,
        landed = -100,
        nextProbe;

    public void Reset()
    {
        peak = float.NegativeInfinity;
        landed = -100;
        nextProbe = 0;
    }

    public bool Observe(float now, float z, bool grounded, float rise)
    {
        peak = Math.Max(peak, z);
        if (!grounded)
            return false;
        if (peak - z >= 128)
        {
            landed = now;
            nextProbe = now + .5f;
        }
        peak = z;
        if (rise < 128)
        {
            landed = -100;
            return false;
        }
        if (now < nextProbe || now - landed > 12)
            return false;
        nextProbe = now + 1.5f;
        return true;
    }
}

public sealed class FailedApproachWatch
{
    private float since = -1,
        x,
        y,
        z;

    public bool Observe(float now, bool eligible, float px, float py, float pz)
    {
        if (!eligible)
        {
            since = -1;
            return false;
        }
        if (
            since < 0
            || now < since
            || (px - x) * (px - x) + (py - y) * (py - y) + (pz - z) * (pz - z) > 24 * 24
        )
        {
            since = now;
            x = px;
            y = py;
            z = pz;
            return false;
        }
        if (now - since < 6)
            return false;
        since = now;
        return true;
    }
}

public static class TraversalRecovery
{
    // A damaging lift can leave native pathfinding pushing back toward the
    // floor. Preserve forward input across its lip for the same short walk leg.
    public static bool CarryOverLift(float age, float rise, float dx, float dy, float dz, bool grounded) =>
        !grounded
        && age is >= 0 and < 3
        && rise >= 72
        && dz is >= -448 and <= -64
        && dx * dx + dy * dy is >= 32 * 32 and <= 384 * 384;

    // Only join an independent walk-in route near its start. Never reseed on
    // an old ancestor, a terminal marker, or the far side of a required action.
    public static int AdjacentStart(RouteGraph graph, GraphCursor cursor, float x, float y, float z)
    {
        int current = cursor.TargetIndex;
        if (
            cursor.TrialFork >= 0
            || cursor.RouteLocked
            || graph.FinishIndex < 0
            || current == graph.FinishIndex
            || graph.Points[current].Movement is not ("walk" or "jump")
            || cursor.IsVerticalBoarding(current)
        )
            return -1;
        int end = current;
        if (graph.Next[current] is [var last] && graph.Points[current].Movement == "jump")
            end = last;
        if (graph.Next[end].Length != 0 || graph.Points[end].Movement != "walk" || end == graph.FinishIndex)
            return -1;
        var terminal = graph.Points[end];
        if (
            terminal.Z - z is < 40 or > 176
            || Math.Pow(terminal.X - x, 2) + Math.Pow(terminal.Y - y, 2) > 100 * 100
        )
            return -1;
        // Only the literal start of an independent segment, directly under a
        // stranded endpoint. Never skip a task or join a segment leading back here.
        int best = -1;
        float distance = 72 * 72;
        for (int j = 0; j < graph.Points.Length; j++)
        {
            var p = graph.Points[j];
            if (
                graph.Previous[j].Length != 0
                || graph.Next[j].Length == 0
                || p.Movement != "walk"
                || Math.Abs(p.Z - z) > 16
                || j == graph.FinishIndex
            )
                continue;
            float gap = (x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y);
            if (gap > distance)
                continue;
            var seen = new HashSet<int>();
            var pending = new Stack<int>();
            pending.Push(j);
            while (pending.TryPop(out int node))
            {
                if (!seen.Add(node))
                    continue;
                if (node == current || node == end)
                    break;
                foreach (int next in graph.Next[node])
                    if (!seen.Contains(next))
                        pending.Push(next);
            }
            if (seen.Contains(current) || seen.Contains(end))
                continue;
            best = j;
            distance = gap;
        }
        return best;
    }

    // A fallen bot can be below a locked climb indefinitely. Only accept
    // nearby walk points that feed back into that climb, never a shortcut.
    public static IEnumerable<int> LowerApproaches(
        RouteGraph graph,
        GraphCursor cursor,
        float x,
        float y,
        float z
    )
    {
        int target = cursor.TargetIndex;
        var goal = graph.Points[target];
        if (
            cursor.Finished
            || cursor.TrialFork >= 0
            || goal.Movement is not ("walk" or "lock" or "attack")
            || goal.Z - z < 192
            || cursor.IsVerticalBoarding(target)
        )
            yield break;

        var seen = new HashSet<int>();
        var candidates = new List<(float Cost, int Node)>();
        var pending = new Queue<int>();
        pending.Enqueue(target);
        while (pending.TryDequeue(out var node))
        {
            if (!seen.Add(node))
                continue;
            var p = graph.Points[node];
            float dx = p.X - x,
                dy = p.Y - y,
                dz = p.Z - z;
            if (p.Movement is "walk" or "lock" && Math.Abs(dz) <= 32 && dx * dx + dy * dy <= 160 * 160)
                candidates.Add((GroundRouteRejoin.LevelCost(dx, dy, dz), node));
            foreach (int previous in graph.Previous[node])
                pending.Enqueue(previous);
        }
        foreach (var candidate in candidates.OrderBy(c => c.Cost).Take(3))
            yield return candidate.Node;
    }

    public static IEnumerable<int> FallEntrances(
        RouteGraph graph,
        GraphCursor cursor,
        float x,
        float y,
        float z
    )
    {
        if (
            cursor.Finished
            || cursor.RouteLocked
            || cursor.TrialFork >= 0
            || cursor.IsVerticalBoarding(cursor.TargetIndex)
        )
            yield break;
        int target = cursor.TargetIndex;
        var goal = graph.Points[target];
        if (
            goal.Z - z < 128
            || goal.Movement is not ("walk" or "jump" or "ladder" or "slow")
            || graph.DescendingLadders[target]
        )
            yield break;
        var candidates = new List<(float Cost, int Node)>();
        for (int i = 0; i < graph.Points.Length; i++)
        {
            var p = graph.Points[i];
            if (p.Movement != "walk" || Math.Abs(p.Z - z) > 24 || graph.Next[i].Length == 0)
                continue;
            float dx = p.X - x,
                dy = p.Y - y;
            if (dx * dx + dy * dy > 224 * 224)
                continue;
            int root = i;
            for (
                int step = 0;
                step < GraphCursor.BackwardPointLimit && graph.Previous[root].Length == 1;
                step++
            )
            {
                int prior = graph.Previous[root][0];
                if (graph.Points[prior].Movement != "walk" || graph.Next[prior].Length != 1)
                    break;
                root = prior;
            }
            if (graph.Previous[root].Length == 0)
                candidates.Add((GroundRouteRejoin.LevelCost(dx, dy, p.Z - z), i));
        }
        if (candidates.Count == 0)
            yield break;
        var ancestors = new HashSet<int>();
        var queue = new Queue<int>();
        queue.Enqueue(cursor.ProgressTarget);
        while (queue.Count > 0)
        {
            int node = queue.Dequeue();
            if (ancestors.Add(node))
                foreach (int previous in graph.Previous[node])
                    queue.Enqueue(previous);
        }
        foreach (var entry in candidates.OrderBy(c => c.Cost).Where(c => !ancestors.Contains(c.Node)).Take(3))
            yield return entry.Node;
    }

    public static int[] RetryApproaches(RouteGraph graph, GraphCursor cursor, float x, float y, float z)
    {
        var queue = new Queue<(int Node, int Depth)>();
        var seen = new HashSet<int>();
        var candidates = new List<(int Point, float Score)>();
        queue.Enqueue((cursor.TargetIndex, 0));
        while (queue.Count > 0)
        {
            var item = queue.Dequeue();
            if (!seen.Add(item.Node))
                continue;
            var p = graph.Points[item.Node];
            float dx = p.X - x,
                dy = p.Y - y,
                dz = p.Z - z,
                dist = dx * dx + dy * dy;
            if (
                item.Depth > 0
                && cursor.CanRejoin(item.Node)
                && p.Movement is "walk" or "slow" or "jump" or "crouch"
                && MathF.Abs(dz) <= 24
                && dist >= 32 * 32
                && dist <= 256 * 256
            )
                candidates.Add((item.Node, dist + 4 * dz * dz + (p.Movement == "crouch" ? 64 * 64 : 0)));
            if (item.Depth < GraphCursor.BackwardPointLimit)
                foreach (int prior in graph.Previous[item.Node])
                    queue.Enqueue((prior, item.Depth + 1));
        }
        return candidates.OrderBy(c => c.Score).Select(c => c.Point).Take(8).ToArray();
    }

    // A recorded step off a ledge must be distinct from an elevator or
    // a long downhill walk. The runtime still verifies the landing and shaft.
    // The cursor may advance a full arrival radius before the start of this
    // segment. Keep steering across that handoff inside the same narrow lane.
    public static bool LongLane(
        GraphPoint start,
        GraphPoint end,
        float x,
        float y,
        float z,
        float arrivalRadius
    )
    {
        if (
            start.Movement != "walk"
            || end.Movement != "walk"
            || Math.Abs(end.Z - z) > 16
            || Math.Abs(end.Z - start.Z) > 18
        )
            return false;
        float u = end.X - start.X,
            v = end.Y - start.Y,
            dx = end.X - x,
            dy = end.Y - y;
        float length = u * u + v * v,
            along = u * dx + v * dy,
            side = u * dy - v * dx;
        return length > 420 * 420
            && dx * dx + dy * dy > 420 * 420
            && along > 0
            && along <= length + arrivalRadius * MathF.Sqrt(length)
            && side * side <= 64 * 64 * length;
    }

    public static bool WalkOff(GraphPoint from, GraphPoint goal, float x, float y, float z)
    {
        if (
            from.Movement != "walk"
            || goal.Movement != "walk"
            || Math.Abs(z - from.Z) > 20
            || z - goal.Z is < 169 or > 448
        )
            return false;
        float dx = goal.X - from.X,
            dy = goal.Y - from.Y;
        float dist = dx * dx + dy * dy;
        return dist is >= 72 * 72 and <= 288 * 288
            && (x - from.X) * (x - from.X) + (y - from.Y) * (y - from.Y) <= 84 * 84;
    }

    public static bool DropHeight(float height) => height >= 32 && height <= 256;

    public static int NearbyAfterJump(RouteGraph graph, float x, float y, float z)
    {
        int result = -1;
        float best = float.MaxValue;
        for (int i = 0; i < graph.Points.Length; i++)
        {
            var p = graph.Points[i];
            if (
                p.Movement
                    is not ("walk" or "try" or "lock" or "slow" or "wait" or "stack" or "crouch" or "jump")
                || MathF.Abs(p.Z - z) > 32
            )
                continue;
            float dx = p.X - x,
                dy = p.Y - y,
                dz = p.Z - z,
                dist = dx * dx + dy * dy;
            if (dist > 256 * 256)
                continue;
            float score = dist + 4 * dz * dz;
            if (score < best)
            {
                result = i;
                best = score;
            }
        }
        return result;
    }

    public static (float X, float Y)[] LocalCrawlSteps(float dx, float dy, int attempt)
    {
        float length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < 24)
            return Array.Empty<(float, float)>();
        float fx = dx / length,
            fy = dy / length,
            side = (attempt & 1) == 0 ? 1 : -1;
        return new[] { (16f, 28f), (0f, 28f), (-12f, 24f) }
            .SelectMany(pair =>
                new[] { side, -side }.Select(sign =>
                    (fx * pair.Item1 - fy * sign * pair.Item2, fy * pair.Item1 + fx * sign * pair.Item2)
                )
            )
            .ToArray();
    }

    public static (float X, float Y)[] CrawlOffsets(float dx, float dy)
    {
        float length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < 1)
            return Array.Empty<(float, float)>();
        return new[] { 24f, -24, 48, -48, 72, -72 }
            .Select(side => (-dy / length * side, dx / length * side))
            .ToArray();
    }

    public static int PipeExit(RouteGraph graph, int landing, float fromX, float fromY, float ladderYaw)
    {
        var p = graph.Points[landing];
        float away = (ladderYaw + 180) * MathF.PI / 180;
        return graph
            .Next[landing]
            .FirstOrDefault(
                i =>
                {
                    var n = graph.Points[i];
                    float dx = n.X - p.X,
                        dy = n.Y - p.Y;
                    return n.Movement is "walk" or "slow" or "crouch"
                        && MathF.Abs(n.Z - p.Z) <= 18
                        && dx * dx + dy * dy <= 128 * 128
                        && (n.X - fromX) * MathF.Cos(away) + (n.Y - fromY) * MathF.Sin(away) > 16;
                },
                landing
            );
    }
}

// Local coordinates only. These predicates are also exercised after rotating
// and translating the same layouts in the state tests.
public static class RouteTerrain
{
    public static (float X, float Y)? SteerAgainstDrift(float dx, float dy, float vx, float vy)
    {
        if (RouteJump.Direction(dx, dy) is not { } aim)
            return null;
        float sideways = aim.X * vy - aim.Y * vx;
        float correction = Math.Clamp(sideways / 160, -1.5f, 1.5f);
        return (aim.X + correction * aim.Y, aim.Y - correction * aim.X);
    }

    // Ordinary terrain steering stops at one standing hull of rise.
    // Probe taller walking legs only when the grade allows a continuous ramp.
    public static bool RisingWalk(GraphPoint start, GraphPoint end)
    {
        float rise = end.Z - start.Z,
            dx = end.X - start.X,
            dy = end.Y - start.Y;
        return start.Movement == "walk"
            && end.Movement == "walk"
            && rise > 72
            && rise * rise <= dx * dx + dy * dy;
    }

    public static bool OnRise(RouteGraph graph, int from, int to, float feet)
    {
        if (from < 0 || !graph.Next[from].Contains(to))
            return false;
        var start = graph.Points[from];
        var end = graph.Points[to];
        if (end.Z - feet <= 18 || end.Movement != "walk")
            return false;
        if (RisingWalk(start, end))
            return true;

        // The arrival radius can advance the cursor before the bot crests
        // the ramp. Keep steering on a straight continuation until it's up.
        return start.Z - feet > 18
            && graph.Previous[from] is [var prior]
            && RisingWalk(graph.Points[prior], start)
            && (start.X - graph.Points[prior].X) * (end.X - start.X)
                + (start.Y - graph.Points[prior].Y) * (end.Y - start.Y)
                > 0;
    }

    public static bool Inclined(GraphPoint a, GraphPoint b)
    {
        if (a.Movement != "ladder" || b.Movement != "ladder" || b.Z - a.Z < 30)
            return false;
        float dx = b.X - a.X,
            dy = b.Y - a.Y,
            dz = b.Z - a.Z,
            span = dx * dx + dy * dy;
        if (span < 4 * 4 || span > 128 * 128 || span > dz * dz)
            return false;
        float heading = (a.LadderYaw ?? b.LadderYaw ?? 0) * MathF.PI / 180;
        return dx * MathF.Cos(heading) + dy * MathF.Sin(heading) > MathF.Sqrt(span) * .55f;
    }

    public static bool[] InclinedClimbs(RouteGraph graph)
    {
        var result = new bool[graph.Points.Length];
        for (int i = 0; i < result.Length; i++)
            foreach (int n in graph.Next[i])
                if (Inclined(graph.Points[i], graph.Points[n]))
                    result[i] = result[n] = true;
        for (int i = 0; i < result.Length; i++)
            if (
                graph.Points[i].Movement == "walk"
                && (
                    graph.Next[i].Any(n => graph.Points[n].Movement == "ladder" && result[n])
                    || graph.Previous[i].Any(n => graph.Points[n].Movement == "ladder" && result[n])
                )
            )
                result[i] = true;
        return result;
    }

    public static (float X, float Y) Ahead(float x, float y, float tx, float ty, float limit, float side = 0)
    {
        float dx = tx - x,
            dy = ty - y,
            d = MathF.Sqrt(dx * dx + dy * dy);
        if (d < 1)
            return (x, y);
        float step = Math.Min(limit, d);
        return (x + (dx * step - dy * side) / d, y + (dy * step + dx * side) / d);
    }

    public static float SafeFraction(int missing, int samples) => Math.Clamp((missing - 3f) / samples, 0, 1);

    public static bool LowObstacle(bool low, bool high, bool landing) => low && !high && landing;

    public static bool Narrow(bool center, bool left, bool right) => center && (!left || !right);
}
