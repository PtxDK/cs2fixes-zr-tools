namespace Nvm.ZRTools;

// The plugins load in separate contexts. Share only BCL values, keyed by
// serial-bearing pawn handles so slot reuse cannot transfer a follow order.
internal static class BotFollowers
{
    private const string Key = "Nvm.ZRTools.BotFollowers";

    public static Dictionary<uint, uint>? Active
    {
        get => AppDomain.CurrentDomain.GetData(Key) as Dictionary<uint, uint>;
        set => AppDomain.CurrentDomain.SetData(Key, value);
    }

    public static bool Toggle(Dictionary<uint, uint> orders, uint bot, uint leader)
    {
        if (orders.TryGetValue(bot, out var current) && current == leader)
        {
            orders.Remove(bot);
            return false;
        }
        orders[bot] = leader;
        return true;
    }

    public static void Prune(Dictionary<uint, uint> orders, HashSet<uint> alive)
    {
        foreach (var (bot, leader) in orders)
            if (!alive.Contains(bot) || !alive.Contains(leader))
                orders.Remove(bot);
    }
}
