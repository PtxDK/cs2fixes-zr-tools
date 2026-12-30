using Nvm.ZRTools;

namespace Nvm.Routes;

// Jump points are takeoff positions. Their outgoing graph edge supplies the travel direction.
public static class RouteJump
{
    public const float RunUpSeconds = .3f;

    public static bool AtTakeoff(float dx, float dy, float dz, float radius = 8) =>
        dx * dx + dy * dy <= radius * radius && Math.Abs(dz) <= 24;

    // On a short staircase, centering after landing can walk off the lip.
    // Only loosen XY once the bot is on the raised step.
    public static int TakeoffRadius(GraphPoint? prior, GraphPoint step, float feetZ) =>
        Math.Abs(step.Z - feetZ) <= 8 && RaisedStep(prior, step) ? 24 : 8;

    // A landing about one jump away gives us time to correct lateral drift.
    // Nearby markers can lie behind the bot before it comes down.
    public static bool LevelLanding(GraphPoint start, GraphPoint end) =>
        start.Movement == "jump"
        && end.Movement == "walk"
        && Math.Abs(end.Z - start.Z) <= 22
        && Math.Pow(end.X - start.X, 2) + Math.Pow(end.Y - start.Y, 2) is >= 128 * 128 and <= 224 * 224;

    // Give a running bot room across the takeoff line, never along it.
    // A wider circle would launch early and shorten the useful range.
    public static bool RunningAcross(GraphPoint start, GraphPoint end, float dx, float dy, float vx, float vy)
    {
        if (!LevelLanding(start, end))
            return false;
        float x = end.X - start.X,
            y = end.Y - start.Y;
        float length = MathF.Sqrt(x * x + y * y);
        return Math.Abs(dx * x + dy * y) <= 8 * length
            && dx * dx + dy * dy <= 20 * 20
            && vx * x + vy * y >= 120 * length;
    }

    // Aim through the gap until the bot has actually caught the ladder.
    public static bool LadderLanding(GraphPoint start, GraphPoint end) =>
        start.Movement == "jump"
        && end.Movement == "ladder"
        && RaisedCrouch(end.Z - start.Z)
        && Math.Pow(start.X - end.X, 2) + Math.Pow(start.Y - end.Y, 2) is >= 96 * 96 and <= 192 * 192;

    public static bool RaisedStep(GraphPoint? prior, GraphPoint step) =>
        prior is { Movement: "jump" } launch
        && step.Movement == "jump"
        && RaisedCrouch(step.Z - launch.Z)
        && Math.Pow(launch.X - step.X, 2) + Math.Pow(launch.Y - step.Y, 2) <= 128 * 128;

    // A flight of jumps can end on a walk marker. Allow the same run-up
    // and drift correction for that last rise, especially after a turn.
    public static bool StepExit(RouteGraph graph, int landing)
    {
        var end = graph.Points[landing];
        if (end.Movement != "walk" || graph.Previous[landing] is not [var prior])
            return false;
        var start = graph.Points[prior];
        return RaisedCrouch(end.Z - start.Z)
            && Math.Pow(end.X - start.X, 2) + Math.Pow(end.Y - start.Y, 2) <= 144 * 144
            && graph.Previous[prior].Any(i => RaisedStep(graph.Points[i], start));
    }

    // A missed hop can leave the bot against the next riser, outside the
    // normal takeoff radius. Jump up to the marker before using its exit.
    public static bool RetryStep(GraphPoint prior, GraphPoint step, float x, float y, float z) =>
        RaisedStep(prior, step)
        && Math.Abs(z - prior.Z) <= 18
        && RaisedCrouch(step.Z - z)
        && Math.Pow(x - step.X, 2) + Math.Pow(y - step.Y, 2) <= 64 * 64;

    public static bool ShortChain(GraphPoint start, GraphPoint end) =>
        RaisedStep(start, end)
        || start.Movement == "jump"
            && end.Movement == "jump"
            && Math.Abs(start.Z - end.Z) <= 20
            && Math.Pow(start.X - end.X, 2) + Math.Pow(start.Y - end.Y, 2) <= 192 * 192;

    // On a short platform followed by a hard turn, carrying full speed across
    // the landing leaves no room to turn. Cache the landing at launch.
    public static bool PrecisionTurn(GraphPoint start, GraphPoint end, GraphPoint next)
    {
        if (
            start.Movement != "jump"
            || end.Movement != "walk"
            || Math.Abs(end.Z - start.Z) > 12
            || Math.Abs(next.Z - end.Z) > 20
        )
            return false;
        float x = end.X - start.X,
            y = end.Y - start.Y,
            u = next.X - end.X,
            v = next.Y - end.Y;
        float a = x * x + y * y,
            b = u * u + v * v;
        return a >= 70 * 70
            && a <= 172 * 172
            && b >= 16 * 16
            && b <= 160 * 160
            && x * u + y * v < .45f * MathF.Sqrt(a * b);
    }

    public static bool Brake(float elapsed, float remaining, float speed, float height, float verticalSpeed)
    {
        if (elapsed < .12f || elapsed > .85f || height < 0 || speed < 55)
            return false;
        // Time until the descending arc intersects the landing plane, at normal gravity.
        float seconds = (verticalSpeed + MathF.Sqrt(verticalSpeed * verticalSpeed + 1600 * height)) / 800;
        return seconds > .04f && speed * seconds > remaining + 7;
    }

    // A sharp turn into a box leaves sideways speed at the takeoff marker.
    // Let ground friction and forward input change the velocity before jumping.
    public static float BoxSettle(GraphPoint start, GraphPoint end, float vx, float vy, bool boxLip = false)
    {
        if (
            start.Movement != "jump"
            || (!boxLip && end.Movement is not ("crouch" or "jump") && !LadderLanding(start, end))
            || !(RaisedCrouch(end.Z - start.Z) || ShortChain(start, end))
        )
            return 0;
        float x = end.X - start.X,
            y = end.Y - start.Y,
            d = MathF.Sqrt(x * x + y * y);
        // Trapped against the lip after a crawl, release duck on the
        // ground before trying to gain height. Never delay a moving hop.
        if (d < 68)
            return end.Movement == "crouch" && vx * vx + vy * vy < 40 * 40 ? .2f : 0;
        if (d > 192)
            return 0;
        float side = Math.Abs(x * vy - y * vx) / d,
            forward = (vx * x + vy * y) / d;
        // With a ladder across a gap, waiting to straighten up can carry
        // a running bot beyond the edge before the jump button is pressed.
        if (forward >= 120 && end.Movement == "ladder")
            return 0;
        // Walking out of a crawl leaves too little momentum to reach the lip.
        // Preserve immediate takeoff on short hops and at running speed.
        if (d >= 96 && side > 90 && side > Math.Abs(forward) * .6f)
            return forward < -50 ? .23f : .16f;
        if (forward >= 120)
            return 0;
        return d < 96 ? .12f : .2f;
    }

    public const float BoxDuckDelay = .03f;

    public static bool RaisedCrouch(float dz) => dz > 18 && dz <= 68;

    // Once forward progress is made, keep the landing as the goal. The normal
    // obstacle controller can jump again there without returning to takeoff.
    public static bool RetryFromStart(float dx, float dy, float dz, float headingX, float headingY) =>
        dz >= -48 && dx * dx + dy * dy <= 64 * 64 && dx * headingX + dy * headingY < 24;

    public static bool FailedRaisedLanding(float targetZ, float actualZ, bool grounded) =>
        grounded && targetZ - actualZ > 18;

    public static bool DuckDuring(float now, float jumpAt, float until, float delay) =>
        now >= jumpAt + delay && now < until;

    public static bool UseCrouch(bool overhead, int cycle) => overhead || (cycle & 1) != 0;

    public static bool CanReach(float dx, float dy, float dz, bool grounded) =>
        grounded && dx * dx + dy * dy <= 28 * 28 && MathF.Abs(dz) <= 24;

    public static (float X, float Y)? Direction(float dx, float dy)
    {
        float length = MathF.Sqrt(dx * dx + dy * dy);
        return float.IsFinite(length) && length >= 8 ? (dx / length, dy / length) : null;
    }

    public static bool HoldForward(float now, float minimumUntil, float maximumUntil, bool airborne) =>
        now < minimumUntil || airborne && now < maximumUntil;
}
