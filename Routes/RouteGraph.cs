#nullable enable
using System.Text.Json.Serialization;

namespace Nvm.Routes;

public sealed record AttackTarget(
    [property: JsonRequired] float X,
    [property: JsonRequired] float Y,
    [property: JsonRequired] float Z,
    string EntityClass = "",
    string EntityName = ""
);

// Stored in the mover's local frame. Entity handles only live for a round.
public sealed record RideAnchor(string EntityClass, string EntityName, float X, float Y, float Z)
{
    public static (float X, float Y) Rotate(float x, float y, float degrees)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180);
        return (x * cos - y * sin, x * sin + y * cos);
    }
}

public readonly record struct GraphPoint(
    float X,
    float Y,
    float Z,
    string Movement = "walk",
    float? LadderYaw = null,
    AttackTarget? Attack = null,
    RideAnchor? Ride = null
);

public sealed class RouteGraph
{
    public GraphPoint[] Points { get; }
    public int FinishIndex { get; internal init; } = -1;
    public int[][] Next { get; }
    public int[][] Previous { get; }
    public double[][] Percent { get; }
    public int[][] AttackGroups { get; }
    public bool[] TightCorners { get; }
    public bool[] DescendingLadders { get; }

    public RouteGraph(
        GraphPoint[] points,
        IEnumerable<int[]> routes,
        IEnumerable<(int From, int To, double Percent)>? weights = null
    )
    {
        if (
            points.Length > 4096
            || points.Any(p => !float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z))
        )
            throw new InvalidOperationException("Invalid route points.");
        if (
            points.Any(p =>
                p.Movement
                    is not (
                        "walk"
                        or "try"
                        or "lock"
                        or "slow"
                        or "wait"
                        or "stack"
                        or "ride"
                        or "ladder"
                        or "jump"
                        or "attack"
                        or "crouch"
                    )
                || (p.Movement == "ladder" && (!p.LadderYaw.HasValue || !float.IsFinite(p.LadderYaw.Value)))
            )
        )
            throw new InvalidOperationException("Invalid route movement instruction.");
        if (
            points.Any(p =>
                p.Movement == "attack"
                && (
                    p.Attack is not { } a
                    || !float.IsFinite(a.X)
                    || !float.IsFinite(a.Y)
                    || !float.IsFinite(a.Z)
                    || Math.Abs(a.X) > 1000000
                    || Math.Abs(a.Y) > 1000000
                    || Math.Abs(a.Z) > 1000000
                    || a.EntityClass.Length > 256
                    || a.EntityName.Length > 256
                )
            )
        )
            throw new InvalidOperationException("Invalid attack target.");
        Points = points;
        var edges = points.Select(_ => new HashSet<int>()).ToArray();
        foreach (var route in routes)
        {
            if (route.Length > 4096 || route.Any(i => i < 0 || i >= points.Length))
                throw new InvalidOperationException("Invalid route node reference.");
            for (int i = 1; i < route.Length; i++)
            {
                if (route[i] == route[i - 1])
                    throw new InvalidOperationException("A route cannot link a point to itself.");
                edges[route[i - 1]].Add(route[i]);
            }
        }
        Next = edges.Select(e => e.OrderBy(i => i).ToArray()).ToArray();
        var incoming = points.Select(_ => new List<int>()).ToArray();
        for (int from = 0; from < Next.Length; from++)
            foreach (int to in Next[from])
                incoming[to].Add(from);
        Previous = incoming.Select(p => p.ToArray()).ToArray();
        // A low first rung need not be a drop. The next rung can take us
        // above the floor we just left.
        bool ClimbsPastEntry(int i) =>
            Next[i] is [var next]
            && points[next].Movement == "ladder"
            && incoming[i].All(prior => points[next].Z > points[prior].Z + 16);

        DescendingLadders = Enumerable
            .Range(0, points.Length)
            .Select(i =>
                points[i].Movement == "ladder"
                && incoming[i].Any(prior => points[prior].Z > points[i].Z + 16)
                && !incoming[i].Any(prior => points[prior].Z < points[i].Z - 16)
                && !ClimbsPastEntry(i)
            )
            .ToArray();
        TightCorners = new bool[points.Length];
        for (int i = 0; i < points.Length; i++)
            foreach (int prev in incoming[i])
            foreach (int next in Next[i])
            {
                float ax = points[i].X - points[prev].X,
                    ay = points[i].Y - points[prev].Y,
                    bx = points[next].X - points[i].X,
                    by = points[next].Y - points[i].Y;
                float a = MathF.Sqrt(ax * ax + ay * ay),
                    b = MathF.Sqrt(bx * bx + by * by);
                if (a >= 32 && b >= 32 && (ax * bx + ay * by) / (a * b) < .7072f)
                    TightCorners[i] = true;
            }
        if (Next.Any(e => e.Length > 100))
            throw new InvalidOperationException("A junction supports at most 100 exits.");
        AttackGroups = points.Select(_ => Array.Empty<int>()).ToArray();
        var parent = Enumerable.Range(0, points.Length).ToArray();
        int Root(int n)
        {
            while (parent[n] != n)
            {
                parent[n] = parent[parent[n]];
                n = parent[n];
            }
            return n;
        }
        for (int from = 0; from < points.Length; from++)
            if (points[from].Movement == "attack")
                foreach (int to in Next[from])
                    if (points[to].Movement == "attack")
                        parent[Root(to)] = Root(from);
        foreach (
            var group in Enumerable
                .Range(0, points.Length)
                .Where(i => points[i].Movement == "attack")
                .GroupBy(Root)
        )
        {
            var members = group.OrderBy(i => i).ToArray();
            foreach (int i in members)
                AttackGroups[i] = members;
        }
        Percent = Next.Select(e => e.Select(_ => 100.0 / e.Length).ToArray()).ToArray();
        if (weights != null)
            foreach (var group in weights.GroupBy(w => w.From))
            {
                if (group.Key < 0 || group.Key >= points.Length)
                    throw new InvalidOperationException("Invalid weighted junction.");
                var values = group.ToArray();
                var exits = Next[group.Key];
                if (
                    values.Length != exits.Length
                    || values.Select(v => v.To).Distinct().Count() != values.Length
                    || values.Any(v => !exits.Contains(v.To) || !double.IsFinite(v.Percent) || v.Percent < 1)
                    || Math.Abs(values.Sum(v => v.Percent) - 100) > .001
                )
                    throw new InvalidOperationException(
                        "Junction percentages must cover every exit and total 100."
                    );
                Percent[group.Key] = exits.Select(to => values.Single(v => v.To == to).Percent).ToArray();
            }
    }

    public static RouteGraph Parse(string json, string map) => SavedRouteDraft.Parse(json, map).BuildGraph();

    public int Nearest(float x, float y, float z)
    {
        int nearest = -1;
        double best = double.MaxValue;
        for (int i = 0; i < Points.Length; i++)
        {
            var p = Points[i];
            double d = Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2) + 4 * Math.Pow(p.Z - z, 2);
            if (d < best)
            {
                nearest = i;
                best = d;
            }
        }
        return nearest;
    }
}
