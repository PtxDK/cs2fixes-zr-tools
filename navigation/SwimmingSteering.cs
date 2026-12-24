using Nvm.Routes;

namespace BotNav;

public readonly record struct SwimDirection(float X, float Y, float Up);

public static class SwimmingSteering
{
    // A chase or current can carry a swimmer past a submerged waypoint.
    // Stay on the same uninterrupted walk segment and never cross a decision.
    public static int PassedTarget(RouteGraph graph, GraphCursor cursor, float x, float y, float z)
    {
        int current = cursor.TargetIndex;
        if (cursor.Finished || cursor.RouteLocked || cursor.TrialFork >= 0 || cursor.RecoveryAnchor >= 0)
            return -1;
        var start = graph.Points[current];
        float dx = x - start.X,
            dy = y - start.Y;
        if (dx * dx + dy * dy < 320 * 320 || start.Movement != "walk")
            return -1;
        int best = -1;
        float cost = float.PositiveInfinity;
        for (int step = 0; step < 8; step++)
        {
            if (
                cursor.IsVerticalBoarding(current)
                || graph.Next[current] is not [var next]
                || graph.Previous[next].Length != 1
                || next == cursor.TargetIndex
                || !cursor.CanRejoin(next)
            )
                break;
            var p = graph.Points[next];
            if (p.Movement != "walk" || cursor.IsVerticalBoarding(next))
                break;
            float u = x - p.X,
                v = y - p.Y,
                h = z - p.Z;
            float distance = u * u + v * v;
            float score = distance + 2 * h * h;
            if (
                distance <= 240 * 240
                && Math.Abs(h) <= 256
                && score < cost
                && score < .5f * (dx * dx + dy * dy)
            )
            {
                best = next;
                cost = score;
            }
            current = next;
        }
        return best;
    }

    // A missed chain just above the water may leave the bot trying to
    // swim up to an unreachable takeoff. Retrace the same climb from below.
    public static int PreviousMount(RouteGraph graph, GraphCursor cursor, float x, float y, float z)
    {
        int current = cursor.TargetIndex;
        if (
            cursor.Finished
            || cursor.RouteLocked
            || cursor.TrialFork >= 0
            || cursor.RecoveryAnchor >= 0
            || graph.Points[current].Movement is not ("jump" or "walk")
            || graph.Points[current].Z - z < 96
        )
            return -1;
        int mount = -1;
        for (int step = 0; step < GraphCursor.BackwardPointLimit; step++)
        {
            if (
                graph.Previous[current] is not [var prior]
                || graph.Next[prior].Length != 1
                || !cursor.CanRejoin(prior)
            )
                break;
            var p = graph.Points[prior];
            if (p.Movement == "ladder" && !graph.DescendingLadders[prior])
            {
                if (p.Z - z is >= -96 and <= 104 && Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2) <= 280 * 280)
                    mount = prior;
            }
            else if (mount >= 0 || p.Movement is not ("walk" or "jump") || cursor.IsVerticalBoarding(prior))
                break;
            current = prior;
        }
        return mount;
    }

    public static bool LowerLane(float above, float dx, float dy, float dz) =>
        above >= 384 && dz is >= -320 and <= 48 && dx * dx + dy * dy <= 512 * 512;

    public static bool WaterApproach(float rise, float dx, float dy, float dz) =>
        rise >= 96 && dz is >= -192 and <= 12 && dx * dx + dy * dy <= 960 * 960;

    public static bool Active(float water, int oldLevel, bool frozen, bool walking) =>
        !frozen && walking && (oldLevel >= 2 || float.IsFinite(water) && water >= .5f);

    // Use a lower dive threshold only on a sustained, submerged descent.
    // Stop pressing down at the bottom, or when approaching a rise or ladder.
    public static SwimDirection Calculate(
        float dx,
        float dy,
        float dz,
        bool descending = false,
        bool grounded = false
    )
    {
        float length = MathF.Sqrt(dx * dx + dy * dy);
        float up =
            dz > 24 ? 1
            : dz < -48 ? -1
            : 0;
        if (descending && dz < -10 && length >= 48)
            up = grounded ? 0 : -1;
        return length >= 8 ? new(dx / length, dy / length, up) : new(0, 0, up);
    }
}
