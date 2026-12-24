namespace BotNav;

public static class BreakableObstacle
{
    public static bool Eligible(string name, int health, bool takesDamage) =>
        takesDamage
        && health > 0
        && (
            name == "func_shatterglass"
            || name.StartsWith("func_breakable", StringComparison.Ordinal)
            || name.StartsWith("func_physbox", StringComparison.Ordinal)
            || name.StartsWith("prop_physics", StringComparison.Ordinal)
            || name.StartsWith("prop_dynamic", StringComparison.Ordinal)
        );

    public static bool Fresh(float now, float sampled) =>
        float.IsFinite(now) && float.IsFinite(sampled) && now >= sampled && now - sampled <= .6f;

    public static bool Forward(float distance) => float.IsFinite(distance) && distance > 32;
}
