namespace Nvm.ZRTools;

// Session choices deliberately never touch admin files or disk.
public sealed class ImmunityState
{
    private readonly Dictionary<ulong, bool> overrides = new();

    public bool Enabled(ulong steamId, bool eligible, bool configuredDefault) =>
        eligible && (overrides.TryGetValue(steamId, out var value) ? value : configuredDefault);

    public void Set(ulong steamId, bool enabled) => overrides[steamId] = enabled;

    public void ResetMap() => overrides.Clear();
}

public static class KnifePolicy
{
    public static bool Block(int attacker, int victim, bool immune) => attacker == 2 && victim == 3 && immune;

    public static bool Friendly(int attacker, int victim) => attacker == 3 && victim == 3;
}
