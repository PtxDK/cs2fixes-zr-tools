using Nvm.ZRTools;

namespace Nvm.Routes;

public static class RouteCrouch
{
    public static bool Required(RouteGraph graph, GraphCursor cursor) =>
        graph.Points[cursor.TargetIndex].Movement == "crouch"
        || cursor.LastReached >= 0 && graph.Points[cursor.LastReached].Movement == "crouch";

    // Only reset a missed raised landing on the takeoff side of the box.
    public static bool MissedBox(GraphPoint from, GraphPoint to, float x, float y, float z)
    {
        if (
            from.Movement != "jump"
            || to.Movement != "crouch"
            || !RouteJump.RaisedCrouch(to.Z - from.Z)
            || to.Z - z <= 18
            || Math.Abs(z - from.Z) > 18
        )
            return false;
        float dx = to.X - from.X,
            dy = to.Y - from.Y,
            dist2 = dx * dx + dy * dy;
        float cross = (x - from.X) * dy - (y - from.Y) * dx;
        return cross * cross <= 48 * 48 * dist2
            && dist2 >= 16 * 16
            && dist2 <= 256 * 256
            && (x - from.X) * dx + (y - from.Y) * dy < dist2
            && Math.Pow(x - from.X, 2) + Math.Pow(y - from.Y, 2) <= 192 * 192;
    }

    public static bool StandForTakeoff(GraphPoint prior, GraphPoint target, float x, float y, float z) =>
        prior.Movement == "crouch"
        && target.Movement == "jump"
        && Math.Abs(prior.Z - z) <= 18
        && Math.Abs(target.Z - z) <= 18
        && Math.Pow(target.X - x, 2) + Math.Pow(target.Y - y, 2) <= 184 * 184;

    public static bool DroppedBelow(float previousZ, float currentZ) => previousZ - currentZ > 18;

    public static bool LocalDrop(float dz) => dz < -18 && dz >= -96;

    // A low roof over a crouched stick figure.
    public static RouteLadderMarker.Line[] Marker(float x, float y, float z) =>
        new[]
        {
            new RouteLadderMarker.Line(x - 14, y, z + 38, x + 14, y, z + 38),
            new(x - 8, y, z + 28, x, y, z + 32),
            new(x, y, z + 32, x + 6, y, z + 22),
            new(x + 6, y, z + 22, x - 6, y, z + 14),
            new(x - 6, y, z + 14, x + 10, y, z + 8),
            new(x + 6, y, z + 22, x + 14, y, z + 20),
        };
}
