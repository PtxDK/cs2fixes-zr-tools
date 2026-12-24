using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Cvars;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private int? originalInfiniteAmmo,
        appliedInfiniteAmmo;

    private void RestoreInfiniteAmmo()
    {
        RestoreAutomaticAmmo();
        var setting = ConVar<int>.Find("sv_infinite_ammo");
        if (setting != null && originalInfiniteAmmo.HasValue && setting.Value == appliedInfiniteAmmo)
            setting.Value = originalInfiniteAmmo.Value;
        originalInfiniteAmmo = appliedInfiniteAmmo = null;
    }

    private void SetInfiniteAmmo(CCSPlayerController? admin, bool enabled)
    {
        if (admin != null && !CanSetBulletDamage(admin))
            return;
        SetAutoInfiniteAmmoThreshold(0);
        var setting = ConVar<int>.Find("sv_infinite_ammo");
        if (setting == null)
        {
            admin?.PrintToChat(ChatText.AdminError("The server's infinite-ammo setting is unavailable."));
            return;
        }
        originalInfiniteAmmo ??= setting.Value;
        setting.Value = enabled ? 1 : 0;
        appliedInfiniteAmmo = setting.Value;
        Server.PrintToChatAll(
            ChatText.Prefix + $"Server-wide no-reload ammo {(setting.Value == 1 ? "ON" : "OFF")}."
        );
        Console.WriteLine(
            $"[ZRTools] INFINITE AMMO admin={(admin == null ? "server" : admin.SteamID.ToString())}; sv_infinite_ammo={setting.Value}; server_wide=True"
        );
    }

    private object InfiniteAmmoMenu(CCSPlayerController admin)
    {
        var setting = ConVar<int>.Find("sv_infinite_ammo");
        var menu = api!.CreateMenuWithBack(
            $"Server-wide no-reload ammo: {(setting?.Value == 1 ? "ON" : "OFF")}",
            "fun",
            admin
        );
        api.AddMenuOption(
            menu,
            "Enable for the whole server (no reload)",
            p =>
            {
                SetInfiniteAmmo(p, true);
                api.OpenMenu(InfiniteAmmoMenu(p), p);
            },
            setting == null
        );
        api.AddMenuOption(
            menu,
            "Disable no-reload ammo",
            p =>
            {
                SetInfiniteAmmo(p, false);
                api.OpenMenu(InfiniteAmmoMenu(p), p);
            },
            setting == null
        );
        return menu;
    }

    private void InfiniteAmmoCommand(CCSPlayerController? admin, CommandInfo info)
    {
        if (admin != null && !CanSetBulletDamage(admin))
        {
            info.ReplyToCommand(ChatText.Error("You need @css/cheats."));
            return;
        }
        var setting = ConVar<int>.Find("sv_infinite_ammo");
        if (setting == null)
        {
            info.ReplyToCommand("sv_infinite_ammo is unavailable.");
            return;
        }
        string value = info.ArgCount > 1 ? info.GetArg(1).ToLowerInvariant() : "toggle";
        if (value == "status")
        {
            info.ReplyToCommand(
                $"[ZRTools] sv_infinite_ammo={setting.Value}; no_reload={setting.Value == 1}; automatic_threshold={autoInfiniteAmmoThreshold}; server_wide=True"
            );
            return;
        }
        if (info.ArgCount > 2 || value is not ("0" or "1" or "off" or "on" or "toggle"))
        {
            info.ReplyToCommand("Usage: !infiniteammo 1|0 (no argument toggles)");
            return;
        }
        SetInfiniteAmmo(admin, value is "1" or "on" || value == "toggle" && setting.Value != 1);
    }

    private void RegisterInfiniteAmmoTools()
    {
        RegisterAutoInfiniteAmmo();
        RegisterListener<Listeners.OnMapEnd>(RestoreInfiniteAmmo);
        foreach (string command in new[] { "css_infinite_ammo", "css_infiniteammo" })
            AddCommand(command, "Toggle server-wide infinite ammo without reloading", InfiniteAmmoCommand);
    }

    private void RegisterInfiniteAmmoMenu() =>
        api!.RegisterMenu(
            "fun",
            "zr_infinite_ammo",
            "Infinite ammo (server-wide, no reload)",
            (Func<CCSPlayerController, object>)InfiniteAmmoMenu,
            "@css/cheats",
            "css_infiniteammo"
        );
}
