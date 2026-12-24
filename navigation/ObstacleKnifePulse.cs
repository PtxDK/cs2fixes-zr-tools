#nullable enable
namespace BotNav;

public static class ObstacleKnifePulse
{
    public const float CooldownSeconds = 6,
        HoldSeconds = .2f;

    public static bool IsKnife(string? weapon) =>
        weapon != null
        && (weapon.StartsWith("weapon_knife", StringComparison.Ordinal) || weapon == "weapon_bayonet");

    public static bool CanStart(float now, float previous, string? weapon) =>
        float.IsFinite(now)
        && float.IsFinite(previous)
        && now - previous >= CooldownSeconds
        && IsKnife(weapon);

    public static bool Hold(float now, float start) =>
        float.IsFinite(now) && float.IsFinite(start) && now >= start && now - start < HoldSeconds;
}
