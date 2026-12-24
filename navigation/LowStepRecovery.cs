namespace BotNav;

public static class LowStepRecovery
{
    public static bool CanWalkOver(
        bool feetBlocked,
        bool liftClear,
        bool raisedClear,
        bool supportHit,
        bool supportEmbedded,
        float normalZ,
        float rise
    ) =>
        feetBlocked
        && liftClear
        && raisedClear
        && supportHit
        && !supportEmbedded
        && float.IsFinite(normalZ)
        && normalZ >= .5f
        && float.IsFinite(rise)
        && rise > 2
        && rise <= 18;
}
