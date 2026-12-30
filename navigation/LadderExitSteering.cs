namespace BotNav;

public static class LadderExitSteering
{
    public static bool StalledBelowDeck(string next, float rise, float speed, float timeOnLadder) =>
        next == "walk" && rise is > 48 and <= 112 && Math.Abs(speed) < 12 && timeOnLadder >= .6f;

    // Finish stepping onto the deck without turning back to a marker already passed.
    public static bool DeckAhead(float dx, float dy, float exitYaw)
    {
        float angle = exitYaw * MathF.PI / 180;
        return dx * MathF.Cos(angle) + dy * MathF.Sin(angle) > 4;
    }

    public static bool AwaitLanding(
        bool walkTarget,
        bool guided,
        bool onLadder,
        bool walking,
        bool grounded
    ) => walkTarget && (onLadder || guided && (!walking || !grounded));

    public static bool CanDismount(float feet, float floor) => feet >= floor - 2 && feet <= floor + 12;

    public static (float X, float Y) SideDirection(float dx, float dy, float faceYaw)
    {
        float angle = (faceYaw + 90) * MathF.PI / 180,
            x = MathF.Cos(angle),
            y = MathF.Sin(angle);
        float side = dx * x + dy * y;
        return side < 0 ? (-x, -y) : (x, y);
    }

    public static bool OnExitSurface(bool walking, bool grounded, float feet, float floor, float travelled) =>
        walking && grounded && MathF.Abs(feet - floor) <= 8 && travelled >= 20;

    public static float Turn(float current, float desired, float seconds)
    {
        float delta = (desired - current + 540) % 360 - 180;
        return current
            + Math.Clamp(delta, -240 * Math.Clamp(seconds, 0, .1f), 240 * Math.Clamp(seconds, 0, .1f));
    }
}
