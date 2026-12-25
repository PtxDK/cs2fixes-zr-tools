using System.Security.Cryptography;
using System.Text.Json;
using Nvm.Routes;

namespace Nvm.ZRTools;

// Point numbers in files and messages are one-based. A proposal can change
// only X and Y, never graph edges, timing, posture, CT actions or the finish.
internal sealed record WaypointMove(int Point, float X, float Y, int Support, int Score);

internal sealed record WaypointPlan(string Map, string Layout, List<WaypointMove> Moves)
{
    public static string Fingerprint(SavedRouteDraft draft)
    {
        var shape = draft with
        {
            Points = draft
                .Points.Select(p =>
                    p with
                    {
                        AddedAtUtc = default,
                        AddedBy = 0,
                        Quality = null,
                        MapVersion = null,
                    }
                )
                .ToList(),
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(shape)));
    }

    public SavedRouteDraft Apply(SavedRouteDraft draft)
    {
        if (Map != draft.Map || Layout != Fingerprint(draft) || Moves is not { Count: 1 })
            throw new InvalidDataException("No single proposal for the current route.");
        var move = Moves[0];
        int i = move.Point - 1;
        if (!WaypointReview.CanMove(draft.BuildGraph(), i, move.X, move.Y) || move.Support < 3)
            throw new InvalidDataException("Proposed position fails the movement checks.");
        var points = draft.Points.Select(p => p with { Quality = null }).ToList();
        points[i] = points[i] with { X = move.X, Y = move.Y };
        return draft with { Points = points };
    }
}

internal sealed partial class WaypointReview
{
    private readonly Dictionary<int, List<Footprint>> crossings = new();

    private readonly record struct Footprint(float X, float Y, float Seconds);

    private static bool PlainLeg(RouteGraph g, int id)
    {
        if (
            id < 0
            || id >= g.Points.Length
            || g.Previous[id] is not [var before]
            || g.Next[id] is not [var after]
            || before == after
            || g.Next[before].Length != 1
            || g.Previous[after].Length != 1
        )
            return false;
        bool Walk(int index) => g.Points[index].Movement == "walk" && index != g.FinishIndex;
        return Walk(before) && Walk(id) && Walk(after);
    }

    internal static bool CanMove(RouteGraph g, int id, float x, float y)
    {
        if (!PlainLeg(g, id) || !float.IsFinite(x) || !float.IsFinite(y))
            return false;
        var p = g.Points[id];
        var moved = p with { X = x, Y = y };
        if (Distance(p, moved) is < 12 or > 64)
            return false;
        var a = g.Points[g.Previous[id][0]];
        var b = g.Points[g.Next[id][0]];
        // Preserve the order along the original line and leave a full hull
        // width on each side so this cannot collapse a segment.
        float along = (x - a.X) * (b.X - a.X) + (y - a.Y) * (b.Y - a.Y);
        return along > 0
            && along < Square(b.X - a.X) + Square(b.Y - a.Y)
            && Distance(a, moved) >= 48
            && Distance(b, moved) >= 48;
    }

    private void RecordCrossing(
        int id,
        IReadOnlyList<FinishSample> samples,
        Dictionary<int, int> first,
        int start,
        int end
    )
    {
        if (
            !PlainLeg(graph, id)
            || !first.TryGetValue(graph.Previous[id][0], out int prior)
            || prior >= start
        )
            return;
        var p = graph.Points[id];
        // Use an actual position from a continuous, ordered three-point
        // traversal. Do not average across two sides of an obstacle.
        float best = 64 * 64;
        Footprint? contact = null;
        for (int i = start; i < Math.Min(start + 4, end); i++)
        {
            var s = samples[i];
            float d = Square(s.X - p.X) + Square(s.Y - p.Y);
            if (Math.Abs(s.Z - p.Z) > 12 || d > best)
                continue;
            best = d;
            contact = new(s.X, s.Y, samples[end].Time - samples[prior].Time);
        }
        if (contact is not { } sample)
            return;
        if (!crossings.TryGetValue(id, out var list))
            crossings[id] = list = new();
        list.Add(sample);
    }

    // Test just one change per map so the next round has a clear comparison.
    public WaypointPlan Propose(SavedRouteDraft graded)
    {
        var plan = new WaypointPlan(graded.Map, WaypointPlan.Fingerprint(graded), new());
        foreach (int id in crossings.Keys.OrderBy(i => graded.Points[i].Quality!.Score).ThenBy(i => i))
        {
            var grade = graded.Points[id].Quality!;
            if (grade.Score >= 80 || grade.Exits + grade.Blocked < 5 || grade.Slow + grade.Blocked < 3)
                continue;
            var samples = crossings[id]
                .OrderBy(s => s.Seconds)
                .ThenBy(s => s.X)
                .ThenBy(s => s.Y)
                .Take(12)
                .ToArray();
            if (samples.Length < 3)
                continue;
            // Keep the search bounded even when pooling many recordings.
            int Support(Footprint p) => samples.Count(q => Square(p.X - q.X) + Square(p.Y - q.Y) <= 32 * 32);
            var best = samples.OrderByDescending(Support).First();
            int voters = Support(best);
            if (voters < 3 || !CanMove(graph, id, best.X, best.Y))
                continue;
            plan.Moves.Add(new(id + 1, best.X, best.Y, voters, grade.Score));
            break;
        }
        return plan;
    }
}
