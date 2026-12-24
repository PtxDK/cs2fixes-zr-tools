using Nvm.ZRTools;

namespace Nvm.Routes;

// Slow zones cover half of the actual incoming/outgoing graph legs, including slopes.
public static class RouteSlow
{
    public static float Fraction(GraphPoint a, GraphPoint b, float x, float y, float z)
    {
        float dx = b.X - a.X,
            dy = b.Y - a.Y,
            dz = b.Z - a.Z,
            length = dx * dx + dy * dy + dz * dz;
        return length > 0 ? ((x - a.X) * dx + (y - a.Y) * dy + (z - a.Z) * dz) / length : 1;
    }

    public static bool Required(
        RouteGraph graph,
        int previous,
        int target,
        bool finished,
        float x,
        float y,
        float z
    )
    {
        if (finished || target < 0 || target >= graph.Points.Length)
            return false;
        if (previous < 0)
        {
            // A freshly spawned bot has no leg history; use the nearest incoming leg.
            double best = double.MaxValue;
            foreach (int candidate in graph.Previous[target])
            {
                var a = graph.Points[candidate];
                var b = graph.Points[target];
                float t = Math.Clamp(Fraction(a, b, x, y, z), 0, 1);
                double distance =
                    Math.Pow(x - a.X - (b.X - a.X) * t, 2)
                    + Math.Pow(y - a.Y - (b.Y - a.Y) * t, 2)
                    + Math.Pow(z - a.Z - (b.Z - a.Z) * t, 2);
                if (distance < best)
                {
                    best = distance;
                    previous = candidate;
                }
            }
            if (previous < 0)
                return graph.Points[target].Movement == "slow";
        }
        if (previous == target)
            return graph.Points[target].Movement == "slow";
        float fraction = Fraction(graph.Points[previous], graph.Points[target], x, y, z);
        return graph.Points[target].Movement == "slow" && fraction >= .5f
            || graph.Points[previous].Movement == "slow" && fraction <= .5f;
    }

    public static RouteLadderMarker.Line[] Marker(float x, float y, float z, float yaw)
    {
        float dx = MathF.Cos(yaw * MathF.PI / 180) * 8,
            dy = MathF.Sin(yaw * MathF.PI / 180) * 8;
        return new[]
        {
            new RouteLadderMarker.Line(x - dy - dx, y + dx - dy, z + 6, x - dy + dx, y + dx + dy, z + 6),
            new RouteLadderMarker.Line(x + dy - dx, y - dx - dy, z + 6, x + dy + dx, y - dx + dy, z + 6),
        };
    }
}
