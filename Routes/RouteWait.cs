namespace Nvm.Routes;

public static class RouteWait
{
    public static bool Platform(string? kind) =>
        kind is "func_tracktrain" or "func_movelinear" or "func_door" or "func_rotating" or "func_physbox";

    // A landing recorded on a moving deck may now be far below its saved
    // position. Only follow a short, unambiguous walk onto a descending ride.
    public static int DescendingRide(RouteGraph graph, int index)
    {
        for (int step = 0; step <= 4; step++)
        {
            if (graph.Next[index] is not [var next])
                return -1;
            var point = graph.Points[index];
            if (point.Movement == "ride")
            {
                var exit = graph.Points[next];
                return
                    !HorizontalTransport(point, exit)
                    && exit.Movement == "walk"
                    && exit.Z < point.Z - 24
                    && Math.Pow(exit.X - point.X, 2) + Math.Pow(exit.Y - point.Y, 2) >= 96 * 96
                    ? index
                    : -1;
            }
            if (point.Movement != "walk")
                return -1;
            index = next;
        }
        return -1;
    }

    public static bool AtDock(GraphPoint from, GraphPoint board, GraphPoint exit, float x, float y, float z)
    {
        if (
            from.Movement != "walk"
            || board.Movement != "ride"
            || from.Z - board.Z is < 20 or > 72
            || Math.Abs(z - from.Z) > 16
        )
            return false;
        float dx = board.X - from.X,
            dy = board.Y - from.Y;
        return dx * dx + dy * dy is >= 64 * 64 and <= 192 * 192
            && Math.Pow(exit.X - board.X, 2) + Math.Pow(exit.Y - board.Y, 2) > 512 * 512
            && Math.Pow(x - from.X, 2) + Math.Pow(y - from.Y, 2) <= 56 * 56;
    }

    public static bool HorizontalTransport(GraphPoint board, GraphPoint exit) =>
        board.Ride != null && Math.Pow(exit.X - board.X, 2) + Math.Pow(exit.Y - board.Y, 2) > 512 * 512;

    // A vehicle can pick up a waiting player before they walk to the anchor.
    // Once the deck has carried them away, the boarding stop is behind them.
    public static bool CarriedFromDock(
        GraphPoint board,
        GraphPoint exit,
        float x,
        float y,
        uint deck,
        uint ground
    ) =>
        deck != 0
        && deck == ground
        && exit.Movement == "walk"
        && HorizontalTransport(board, exit)
        && Math.Pow(x - board.X, 2) + Math.Pow(y - board.Y, 2) > 192 * 192
        && Math.Pow(x - exit.X, 2) + Math.Pow(y - exit.Y, 2)
            < Math.Pow(board.X - exit.X, 2) + Math.Pow(board.Y - exit.Y, 2);

    // A vehicle can pass the dock before stopping. A raised landing needs
    // a jump, so leave a margin below the maximum crouch-jump height.
    public static bool AtLanding(GraphPoint board, GraphPoint end, float x, float y, float z) =>
        end.Movement == "walk"
        && HorizontalTransport(board, end)
        && z - end.Z is >= -52 and <= 160
        && Math.Pow(end.X - x, 2) + Math.Pow(end.Y - y, 2) <= 164 * 164;

    // A dock can be a short drop or jump from the deck. Check the ship
    // against its recorded stop, so a passing elevator cannot release a queue.
    public static bool AtBerth(GraphPoint board, GraphPoint at, GraphPoint exit, float x, float y, float z) =>
        HorizontalTransport(board, exit)
        && Math.Pow(board.X - at.X, 2) + Math.Pow(board.Y - at.Y, 2) <= 24 * 24
        && Math.Abs(board.Z - at.Z) <= 12
        && at.Z - z is >= -72 and <= 56
        && Math.Pow(at.X - x, 2) + Math.Pow(at.Y - y, 2) <= 164 * 164;

    public static bool Arrived(GraphPoint point, float x, float y, float z, bool grounded) =>
        grounded
        && Math.Pow(point.X - x, 2) + Math.Pow(point.Y - y, 2) <= 24 * 24
        && Math.Abs(point.Z - z) <= 24;

    // A passing platform can cross the same boarding point in both directions.
    // Wait out the return trip. A stopped car can be boarded in either direction.
    public static bool Returning(GraphPoint at, GraphPoint exit, float dx, float dy, float dz) =>
        dx * dx + dy * dy + dz * dz > 1
        && dx * (exit.X - at.X) + dy * (exit.Y - at.Y) + dz * (exit.Z - at.Z) < 0;

    // The projected goal belongs to the point sampled before the cursor moved.
    // Wait for a fresh observation on either side of an attached platform.
    public static bool ReadyToProbe(GraphPoint sampled, GraphPoint target) =>
        sampled == target || (sampled.Ride == null && target.Ride == null);

    public static bool ExitNearby(GraphPoint next, float x, float y, float z) =>
        Math.Pow(next.X - x, 2) + Math.Pow(next.Y - y, 2) <= 192 * 192 && Math.Abs(next.Z - z) <= 18;

    public static bool Release(bool nearby, bool corridorClear, bool floorSupported) =>
        nearby && corridorClear && floorSupported;

    public static string Label(string movement) =>
        movement == "try" ? "TRY"
        : movement == "jump" ? "JUMP"
        : movement == "lock" ? "LOCK"
        : movement == "ride" ? "RIDE"
        : movement == "slow" ? "SLOW"
        : movement == "stack" ? "STACK"
        : movement == "wait" ? "WAIT"
        : movement == "crouch" ? "CROUTCH"
        : "";
}

public sealed class StackWindows
{
    private readonly Dictionary<(float X, float Y, float Z, int Node), float> deadlines = new();

    public float Join(GraphPoint point, int node, float now)
    {
        var key = (point.X, point.Y, point.Z, node);
        if (!deadlines.TryGetValue(key, out float until) || now >= until)
            deadlines[key] = until = now + 20;
        return until;
    }

    public void Clear() => deadlines.Clear();
}
