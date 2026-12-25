using Nvm.ZRTools;

namespace Nvm.Routes;

public static class RouteCrouch
{
    public static bool Required(RouteGraph graph, GraphCursor cursor) =>
        graph.Points[cursor.TargetIndex].Movement == "crouch"
        || cursor.LastReached >= 0 && graph.Points[cursor.LastReached].Movement == "crouch";

    // A walk on a box lip may precede a crawl or another step up.
    // The usual walk radius would accept that marker from the floor.
    public static bool IsBoxLanding(RouteGraph graph, int id) =>
        graph.Points[id].Movement == "walk"
        && graph.Previous[id] is [var prior]
        && graph.Points[prior].Movement == "jump"
        && graph.Next[id] is [var next]
        && (
            graph.Points[next].Movement == "crouch"
            || graph.Points[next].Movement == "walk"
                && RouteJump.RaisedCrouch(graph.Points[next].Z - graph.Points[id].Z)
        )
        && RouteJump.RaisedCrouch(graph.Points[id].Z - graph.Points[prior].Z);

    public static bool IsUpperStep(RouteGraph graph, int id) =>
        graph.Points[id].Movement == "walk"
        && graph.Previous[id] is [var lip]
        && RouteJump.RaisedCrouch(graph.Points[id].Z - graph.Points[lip].Z)
        && IsBoxLanding(graph, lip);

    public static bool SteerLanding(RouteGraph graph, int id, float feetZ, bool marker) =>
        RouteJump.RaisedCrouch(graph.Points[id].Z - feetZ)
        && (
            IsUpperStep(graph, id)
            || marker && (graph.Points[id].Movement == "crouch" || IsBoxLanding(graph, id))
        );

    // Only reset a missed raised landing on the takeoff side of the box.
    public static bool MissedBox(GraphPoint from, GraphPoint to, float x, float y, float z)
    {
        if (
            from.Movement != "jump"
            || to.Movement is not ("crouch" or "walk")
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

    // A 16-unit probe sweeps 32 units each way. It needs about 16 more
    // units of travel for a full hull. The final sweep checks the actual fit.
    public static float? OpeningOffset(float left, float right) =>
        left + right < .49f ? null : 16 * (right - left);

    // Aim into the gap with a short lookahead for lateral momentum.
    public static (float X, float Y) Align(float fx, float fy, float dx, float dy, float vx, float vy)
    {
        float error = fx * dy - fy * dx;
        float speed = fx * vy - fy * vx;
        float side = Math.Clamp((error - .05f * speed) * .6f, -6, 6);
        return (fx - fy * side, fy + fx * side);
    }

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
