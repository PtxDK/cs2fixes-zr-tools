namespace BotNav;

// Sampled by the route update. A takeoff does not reset horizontal progress.
internal sealed class ObstacleRetry
{
    private int target = -1;
    private float since,
        x,
        y,
        floor,
        stableHeight,
        stableSince,
        lastSample = -100,
        nextAttempt;
    private int rises;
    private bool aboveFloor;
    private int side = 1;

    public int Observe(int goal, float now, float px, float py, float z, bool grounded, bool stepUp = false)
    {
        bool restart =
            target != goal || now - lastSample > .6f || (px - x) * (px - x) + (py - y) * (py - y) > 40 * 40;
        lastSample = now;
        if (restart)
        {
            target = goal;
            since = now;
            x = px;
            y = py;
            stableHeight = floor = z;
            stableSince = now;
            aboveFloor = false;
            rises = 0;
            return 0;
        }
        // The engine can land and take off again between two samples.
        // A pawn wedged above the floor can also stay flagged airborne.
        if (Math.Abs(z - stableHeight) > 6)
        {
            stableHeight = z;
            stableSince = now;
        }
        floor = Math.Min(floor, z);
        if (z <= floor + 10)
            aboveFloor = false;
        if (!grounded && !aboveFloor && z >= floor + 20)
        {
            rises++;
            aboveFloor = true;
        }
        // At the foot of a nearby step, try a fresh run-up before native
        // navigation backs away. Keep the same cooldown and lane checks.
        float delay =
            grounded && stepUp ? 1f
            : rises > 0 ? 2.25f
            : 4f;
        if ((!grounded && rises < 2 && now - stableSince < 4) || now < nextAttempt || now - since < delay)
            return 0;

        nextAttempt = now + 3;
        since = now;
        floor = z;
        rises = 0;
        aboveFloor = false;
        side = -side;
        return side;
    }
}
