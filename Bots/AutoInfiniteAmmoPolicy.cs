namespace Nvm.ZRTools;

internal static class AutoInfiniteAmmoPolicy
{
    public static bool Enabled(int threshold, int humans, int zombies) =>
        threshold >= 1 && threshold <= 64 && humans > 0 && zombies >= (long)humans * threshold;
}
