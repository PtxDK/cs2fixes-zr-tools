namespace Nvm.ZRTools;

internal static class ChatText
{
    // Matches CS2Fixes ZR_PREFIX: green prefix, default-colored body.
    public const string Prefix = " \u0004[Zombie:Reborn]\u0001 ";
    public const string AdminPrefix = " \u0004[ZR-Tools]\u0001 \u000E[ADMIN]\u0001 ";

    public static string AdminError(string text) => AdminPrefix + "\u0007" + text + "\u0001";

    public static string State(bool enabled) => (enabled ? "\u0004ON" : "\u0007OFF") + "\u0001";

    public static string Error(string text) => Prefix + "\u0007" + text + "\u0001";

    public static string Player(string name) =>
        "\u0010" + new string(name.Where(c => !char.IsControl(c)).ToArray()) + "\u0001";
}
