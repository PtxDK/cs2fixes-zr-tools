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
            || graph.Points[current].Z - z < 96
        )
            return -1;

        // Losing contact can leave the cursor on the upper rung itself.
        // Retry only this climb, and only from below normal mounting range.
        bool onChain = graph.Points[current].Movement == "ladder";
        if (onChain)
        {
            if (graph.DescendingLadders[current] || graph.Points[current].Z - z <= 112)
                return -1;
        }
        else if (graph.Points[current].Movement is not ("jump" or "walk"))
            return -1;
        int mount = -1;
        for (int step = 0; step < GraphCursor.BackwardPointLimit; step++)
        {
            // At a merge, only retrace the edge this swimmer actually took.
            var incoming = graph.Previous[current];
            int prior = incoming is [var only] ? only : cursor.LastReached;
            if (
                prior < 0
                || graph.Next[prior] is not [var next]
                || next != current
                || !cursor.CanRejoin(prior)
            )
                break;
            var p = graph.Points[prior];
            if (p.Movement == "ladder" && !graph.DescendingLadders[prior])
            {
                if (p.Z - z is >= -96 and <= 104 && Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2) <= 280 * 280)
                    mount = prior;
            }
            else if (
                onChain
                || mount >= 0
                || p.Movement is not ("walk" or "jump")
                || cursor.IsVerticalBoarding(prior)
            )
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

    public static bool ApproachLadder(RouteGraph graph, int index, float distanceSquared, float rise)
    {
        if (graph.Points[index].Movement != "ladder" || graph.DescendingLadders[index] || rise <= 24)
            return false;
        // Steer into the face near contact on any climb. From deeper water,
        // trust a marked chain to guide the approach to its first rung.
        if (rise <= 112)
            return distanceSquared <= 96 * 96;
        return distanceSquared <= 256 * 256
            && !graph.Previous[index].Any(i => graph.Points[i].Movement == "ladder")
            && !graph.Next[index].Any(i => graph.Points[i].Movement == "ladder");
    }

    // Surface in front of the ladder before closing the gap. Aiming straight
    // at a high marker carries a deep swimmer under the landing instead.
    public static SwimDirection Mount(float dx, float dy, float dz, float yaw)
    {
        float angle = yaw * MathF.PI / 180;
        float x = MathF.Cos(angle),
            y = MathF.Sin(angle);
        float gap = dx * x + dy * y;
        if (dz > 112)
            return Calculate(dx - 72 * x, dy - 72 * y, dz);
        // If the current swept us behind the face, back out under the lip.
        if (gap < -20)
            return Calculate(dx - 64 * x, dy - 64 * y, -64);
        // Release jump near the face so it won't immediately detach the bot.
        return Calculate(dx + 24 * x, dy + 24 * y, gap <= 24 ? 0 : dz);
    }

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
