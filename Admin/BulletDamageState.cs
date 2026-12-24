using System.Globalization;

namespace Nvm.ZRTools;

public sealed class BulletDamageState
{
    private readonly record struct Grant(double Multiplier, bool RequiresPermission);

    private readonly Dictionary<nint, Grant> grants = new();
    public bool Any => grants.Count > 0;

    public static bool TryMultiplier(string value, out double multiplier) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out multiplier)
        && double.IsFinite(multiplier)
        && multiplier >= 0;

    private static void Validate(double multiplier)
    {
        if (!double.IsFinite(multiplier) || multiplier < 0)
            throw new ArgumentOutOfRangeException(nameof(multiplier));
    }

    public void SetSelf(nint key, double multiplier)
    {
        Validate(multiplier);
        if (multiplier == 1)
            grants.Remove(key);
        else
            grants[key] = new(multiplier, true);
    }

    public void SetAll(IEnumerable<nint> connected, double multiplier)
    {
        Validate(multiplier);
        if (multiplier == 1)
        {
            grants.Clear();
            return;
        }
        foreach (var key in connected)
            grants[key] = new(multiplier, false);
    }

    public void Remove(nint key) => grants.Remove(key);

    public void Reset() => grants.Clear();

    public double Multiplier(nint key, bool eligible)
    {
        if (!grants.TryGetValue(key, out var grant))
            return 1;
        if (grant.RequiresPermission && !eligible)
        {
            grants.Remove(key);
            return 1;
        }
        return grant.Multiplier;
    }

    public static float Scale(float damage, uint types, double multiplier)
    {
        if (
            multiplier == 1
            || !double.IsFinite(multiplier)
            || multiplier < 0
            || (types & 0x802) == 0
            || (types & 0x4C) != 0
            || !float.IsFinite(damage)
            || damage <= 0
        )
            return damage;
        // Native entity health uses integers. Keep huge debug multipliers inside a safe finite hit amount.
        return (float)Math.Min((double)damage * multiplier, 1_000_000_000d);
    }
}
