using Nvm.ZRTools;

namespace Nvm.Routes;

// Jump points are takeoff positions. Their outgoing graph edge supplies the travel direction.
public static class RouteJump
{
    public const float RunUpSeconds = .3f;

    public static bool AtTakeoff(float dx, float dy, float dz) =>
        dx * dx + dy * dy <= 8 * 8 && Math.Abs(dz) <= 24;

    public static bool ShortChain(GraphPoint start, GraphPoint end) =>
        start.Movement == "jump"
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
    public static float BoxSettle(GraphPoint start, GraphPoint end, float vx, float vy)
    {
        if (start.Movement != "jump" || end.Movement != "crouch" || !RaisedCrouch(end.Z - start.Z))
            return 0;
        float x = end.X - start.X,
            y = end.Y - start.Y,
            d = MathF.Sqrt(x * x + y * y);
        if (d < 96 || d > 192)
            return 0;
        float side = Math.Abs(x * vy - y * vx) / d,
            forward = (vx * x + vy * y) / d;
        if (side <= 90 || side <= Math.Abs(forward) * .6f)
            return 0;
        // A retreating bot needs extra braking time before the forward run-up.
        return forward < -50 ? .23f : .16f;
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
