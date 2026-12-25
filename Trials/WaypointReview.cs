using Nvm.Routes;

namespace Nvm.ZRTools;

// One pass over existing half-second samples after the test. The route graph
// has no knowledge of the map or any of the scores.
internal sealed partial class WaypointReview
{
    private readonly RouteGraph graph;
    private readonly Dictionary<(int X, int Y), List<int>> cells = new();
    private readonly Evidence[] evidence;

    private sealed class Evidence
    {
        public int Visits,
            Exits,
            Slow,
            Blocked,
            Bypassed;
    }

    private const int Cell = 192;
    private const float Radius = 96;

    private static int Tile(float x) => (int)MathF.Floor(x / Cell);

    public WaypointReview(RouteGraph graph)
    {
        this.graph = graph;
        evidence = graph.Points.Select(_ => new Evidence()).ToArray();
        for (int i = 0; i < graph.Points.Length; i++)
        {
            var p = graph.Points[i];
            for (int x = Tile(p.X - Radius); x <= Tile(p.X + Radius); x++)
            for (int y = Tile(p.Y - Radius); y <= Tile(p.Y + Radius); y++)
            {
                if (!cells.TryGetValue((x, y), out var candidates))
                    cells[(x, y)] = candidates = new();
                candidates.Add(i);
            }
        }
    }

    private static float Square(float x) => x * x;

    private static float Distance(GraphPoint a, GraphPoint b) =>
        MathF.Sqrt(Square(a.X - b.X) + Square(a.Y - b.Y) + Square(a.Z - b.Z));

    // A close point on another floor must not count as a visit.
    private int Nearest(FinishSample sample)
    {
        if (!cells.TryGetValue((Tile(sample.X), Tile(sample.Y)), out var candidates))
            return -1;
        float best = Radius * Radius;
        int closest = -1;
        foreach (int i in candidates)
        {
            var p = graph.Points[i];
            float distance = Square(sample.X - p.X) + Square(sample.Y - p.Y) + 4 * Square(sample.Z - p.Z);
            if (distance < best)
            {
                best = distance;
                closest = i;
            }
        }
        return closest;
    }

    private static bool Discontinuous(FinishSample a, FinishSample b)
    {
        float dt = b.Time - a.Time;
        return dt <= 0
            || dt > .85f
            || Square(b.X - a.X) + Square(b.Y - a.Y) + Square(b.Z - a.Z) > Square(700 * dt + 24);
    }

    // One first approach per bot per point. Splitting at teleports and
    // respawns prevents a catch-up transfer from completing a difficult leg.
    public void Observe(IReadOnlyList<FinishSample> track)
    {
        var seen = new HashSet<int>();
        var first = new Dictionary<int, int>();
        for (int i = 0; i < track.Count; i++)
        {
            if (i > 0 && Discontinuous(track[i - 1], track[i]))
            {
                MeasureLegs(track, first, seen, i - 1);
                first.Clear();
            }
            int point = Nearest(track[i]);
            if (point >= 0)
                first.TryAdd(point, i);
        }
        if (track.Count > 0)
            MeasureLegs(track, first, seen, track.Count - 1);
    }

    private static bool Deliberate(GraphPoint p) => p.Movement is "ride" or "stack" or "attack" or "wait";

    private void MeasureLegs(
        IReadOnlyList<FinishSample> track,
        Dictionary<int, int> first,
        HashSet<int> seen,
        int last
    )
    {
        foreach (var (id, start) in first)
        {
            if (!seen.Add(id))
                continue;
            var count = evidence[id];
            count.Visits++;
            var exits = graph.Next[id];
            var p = graph.Points[id];
            if (exits.Length == 0 || id == graph.FinishIndex || Deliberate(p))
                continue;
            // Coincident nodes compete for the same sample. Flag the
            // spacing in Grade instead of pretending their exit was blocked.
            if (exits.Length == 1 && Distance(p, graph.Points[exits[0]]) < 30)
                continue;
            int destination = -1,
                end = int.MaxValue;
            float longest = 0;
            foreach (int next in exits)
            {
                longest = Math.Max(longest, Distance(p, graph.Points[next]));
                if (first.TryGetValue(next, out int sample) && sample > start && sample < end)
                {
                    destination = next;
                    end = sample;
                }
            }
            // Short traces at round end or immediately before teleport are censored.
            if (destination < 0)
            {
                // A bot may cut a bend, or pass a short leg between samples.
                // Count a downstream sighting separately from physical stalls.
                if (
                    exits is [var skipped]
                    && graph.Next[skipped] is [var after]
                    && first.TryGetValue(after, out int passed)
                    && passed > start
                )
                {
                    count.Bypassed++;
                    continue;
                }
                if (
                    track[last].Time - track[start].Time >= 7 + longest / 110
                    && !exits.Any(i => Deliberate(graph.Points[i]))
                )
                    count.Blocked++;
                continue;
            }
            RecordCrossing(id, track, first, start, end);
            var goal = graph.Points[destination];
            count.Exits++;
            float seconds = track[end].Time - track[start].Time;
            if (!Deliberate(goal) && seconds > 3 + Distance(p, goal) / 180)
                count.Slow++;
        }
    }

    // Quality describes leaving the point. Unvisited nodes keep a geometry
    // estimate. Four prior successes damp isolated misses on rare branches.
    public PointQuality Grade(int id)
    {
        var p = graph.Points[id];
        var exits = graph.Next[id];
        var flags = new List<string>();
        int score = 100;
        void Flag(string reason, int penalty)
        {
            flags.Add(reason);
            score -= penalty;
        }
        if (exits.Length == 0 && graph.Previous[id].Length == 0 && !Deliberate(p) && id != graph.FinishIndex)
            Flag("isolated", 45);
        if (p.Movement == "walk")
        {
            var walks = exits.Select(i => graph.Points[i]).Where(q => q.Movement == "walk").ToArray();
            if (walks.Any(q => Distance(p, q) < 30))
                Flag("close-spacing", 15);
            if (walks.Any(q => Distance(p, q) > 900))
                Flag("long-leg", 10);
            if (walks.Any(q => q.Z - p.Z > 64 && q.Z - p.Z > Distance(p, q) * .45f))
                Flag("steep-rise", 20);
            if (graph.TightCorners[id])
                Flag("turn", 5);
        }
        var e = evidence[id];
        int measured = e.Exits + e.Blocked;
        if (e.Bypassed >= 3 && e.Bypassed > measured)
            flags.Add("next-often-skipped");
        if (measured == 0)
            flags.Add(e.Visits == 0 ? "unobserved" : "no-timed-exit");
        else
        {
            if (measured < 5)
                flags.Add("few-samples");
            int blocked = (int)Math.Round(e.Blocked * 80.0 / (measured + 4));
            int slow = (int)Math.Round(e.Slow * 45.0 / (measured + 4));
            if (blocked > 0)
                Flag("missed-exit", blocked);
            if (slow > 0)
                Flag("slow-exit", slow);
        }
        return new(Math.Max(0, score), e.Visits, e.Exits, e.Slow, e.Blocked, e.Bypassed, flags.ToArray());
    }

    public SavedRouteDraft Annotate(SavedRouteDraft draft)
    {
        var points = draft.Points.Select((p, i) => p with { Quality = Grade(i) }).ToList();
        return draft with { Points = points };
    }
}
