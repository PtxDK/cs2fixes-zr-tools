namespace Nvm.ZRTools;

internal static class AutoBotPopulation
{
    // Spectators may not count towards fill. Infer only the observed human offset
    // from a stable, nonempty roster, never a missing batch or an unrelated cap.
    public static int TrialFillQuota(int target, int quota, int bots, int humans)
    {
        if (target <= 0)
            return 0;
        if (bots <= 0 || quota < bots || quota - bots > humans)
            return quota;
        return target + quota - bots;
    }

    public static bool Enabled(
        bool routeDefault,
        bool configuredEnabled,
        int routePoints,
        bool? manualOverride
    ) => manualOverride ?? (routeDefault ? routePoints > 0 : configuredEnabled);

    public static bool Valid(double perPlayer, int offset, int minimum, int maximum, int totalLimit = 0) =>
        double.IsFinite(perPlayer)
        && perPlayer >= 0
        && perPlayer <= 64
        && offset >= -64
        && offset <= 64
        && minimum >= 0
        && minimum <= 64
        && maximum >= 0
        && maximum <= 64
        && totalLimit >= 0
        && totalLimit <= 64;

    public static int DesiredBots(
        int humans,
        double perPlayer = 1,
        int offset = -1,
        int minimum = 1,
        int maximum = 0,
        int totalLimit = 0
    )
    {
        if (!Valid(perPlayer, offset, minimum, maximum, totalLimit))
            throw new System.ArgumentOutOfRangeException();
        if (humans <= 0)
            return 0;
        double count = System.Math.Max(minimum, System.Math.Ceiling(humans * perPlayer + offset));
        return (int)System.Math.Clamp(count, 0, Limit(humans, maximum, totalLimit));
    }

    private static int Limit(int humans, int maximum, int totalLimit)
    {
        int limit = maximum > 0 ? maximum : int.MaxValue;
        return totalLimit > 0 ? System.Math.Min(limit, System.Math.Max(0, totalLimit - humans)) : limit;
    }

    public static int WithManual(
        int humans,
        int manual,
        double perPlayer = 1,
        int offset = -1,
        int minimum = 1,
        int maximum = 0,
        int totalLimit = 0,
        bool automatic = true,
        int adjustment = 0
    )
    {
        if (manual < 0)
            throw new System.ArgumentOutOfRangeException(nameof(manual));
        if (humans <= 0)
            return 0;
        if (!automatic)
            return manual;

        // Apply the menu adjustment after the minimum, so even the last bot can
        // be removed. Explicit caps still limit the automatic part.
        long count = DesiredBots(humans, perPlayer, offset, minimum, maximum, totalLimit);
        count = System.Math.Clamp(count + adjustment, 0, Limit(humans, maximum, totalLimit));
        return (int)System.Math.Min(int.MaxValue, count + manual);
    }
}
