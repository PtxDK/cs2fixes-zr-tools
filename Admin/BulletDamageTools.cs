using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Commands;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private readonly BulletDamageState bulletDamage = new();
    private long scaledBulletHits;
    private float lastBulletDamageLog = -100;

    private bool CanSetBulletDamage(CCSPlayerController p) =>
        p.IsValid && !p.IsBot && AdminManager.PlayerHasPermissions(p, "@css/cheats");

    private double CurrentBulletMultiplier(CCSPlayerController p) =>
        bulletDamage.Multiplier(p.Handle, CanSetBulletDamage(p));

    private static string MultiplierText(double value) =>
        value.ToString("G", System.Globalization.CultureInfo.InvariantCulture);

    private void SetBulletDamage(CCSPlayerController p, double multiplier)
    {
        if (!CanSetBulletDamage(p))
            return;
        bulletDamage.SetSelf(p.Handle, multiplier);
        p.PrintToChat(
            ChatText.AdminPrefix
                + $"Your bullet damage multiplier: {MultiplierText(multiplier)}x (resets on map change)."
        );
    }

    private void SetAllBulletDamage(CCSPlayerController admin, double multiplier)
    {
        if (!CanSetBulletDamage(admin))
            return;
        var players = Utilities.GetPlayers().Where(p => p.IsValid && !p.IsHLTV).ToArray();
        bulletDamage.SetAll(players.Select(p => p.Handle), multiplier);
        foreach (var player in players.Where(p => !p.IsBot))
            player.PrintToChat(
                ChatText.Prefix
                    + $"An admin set bullet damage to {MultiplierText(multiplier)}x for all connected players (this map)."
            );
        Console.WriteLine(
            $"[ZRTools] BULLET DAMAGE ALL admin={admin.SteamID}; multiplier={MultiplierText(multiplier)}; connected={players.Length}"
        );
    }

    private void BulletDamageCommand(CCSPlayerController? player, CommandInfo info, bool everyone)
    {
        if (player == null)
        {
            info.ReplyToCommand(
                $"[ZRTools] bullet_damage_targets_active={bulletDamage.Any}; scaled_bullet_hits={scaledBulletHits}. Use the multiplier commands in-game."
            );
            return;
        }
        if (!CanSetBulletDamage(player))
        {
            info.ReplyToCommand(ChatText.Error("You need the Fun Commands permission (@css/cheats)."));
            return;
        }
        string value = info.ArgCount > 1 ? info.GetArg(1).ToLowerInvariant() : "toggle";
        if (value == "status")
        {
            info.ReplyToCommand(
                ChatText.AdminPrefix
                    + $"Your bullet damage: {MultiplierText(CurrentBulletMultiplier(player))}x; scaled hits: {scaledBulletHits}."
            );
            return;
        }
        if (info.ArgCount > 2 || everyone && value == "toggle")
        {
            info.ReplyToCommand(
                everyone ? "Usage: !damagemultiplier_all <number>" : "Usage: !damagemultiplier <number>"
            );
            return;
        }
        double multiplier;
        if (value == "off")
            multiplier = 1;
        else if (value == "toggle")
            multiplier = CurrentBulletMultiplier(player) == 1 ? 1000 : 1;
        else if (!BulletDamageState.TryMultiplier(value, out multiplier))
        {
            info.ReplyToCommand(
                "Use a finite nonnegative number, e.g. 2.5 or 1000; 1 restores normal damage."
            );
            return;
        }
        if (everyone)
            SetAllBulletDamage(player, multiplier);
        else
            SetBulletDamage(player, multiplier);
    }

    private object BulletDamageMenu(CCSPlayerController admin, bool everyone)
    {
        var menu = api!.CreateMenuWithBack(
            everyone
                ? "All connected players: bullet damage"
                : $"My bullet damage: {MultiplierText(CurrentBulletMultiplier(admin))}x",
            "fun",
            admin
        );
        foreach (double preset in new[] { .5, 1, 2, 5, 10, 100, 1000 })
        {
            double value = preset;
            api.AddMenuOption(
                menu,
                $"{(everyone ? "All connected players" : "My bullets")}: {MultiplierText(value)}x",
                p =>
                {
                    if (everyone)
                        SetAllBulletDamage(p, value);
                    else
                        SetBulletDamage(p, value);
                    api.OpenMenu(BulletDamageMenu(p, everyone), p);
                }
            );
        }
        api.AddMenuOption(
            menu,
            everyone ? "Custom: !damagemultiplier_all <number>" : "Custom: !damagemultiplier <number>",
            _ => { },
            true
        );
        return menu;
    }

    private void RegisterBulletDamageMenus()
    {
        api!.RegisterMenu(
            "fun",
            "zr_bullet_damage",
            "My bullet damage multiplier",
            (Func<CCSPlayerController, object>)(p => BulletDamageMenu(p, false)),
            "@css/cheats",
            "css_damagemultiplier"
        );
        api.RegisterMenu(
            "fun",
            "zr_bullet_damage_all",
            "All players: bullet damage multiplier",
            (Func<CCSPlayerController, object>)(p => BulletDamageMenu(p, true)),
            "@css/cheats",
            "css_damagemultiplier_all"
        );
        Console.WriteLine(
            "[ZRTools] Registered Fun > bullet damage multiplier (self / all connected). Default 1x."
        );
    }

    private void RegisterBulletDamageTools()
    {
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            bulletDamage.Reset();
            scaledBulletHits = 0;
        });
        RegisterListener<Listeners.OnMapEnd>(bulletDamage.Reset);
        RegisterListener<Listeners.OnClientDisconnect>(slot =>
        {
            var p = Utilities.GetPlayerFromSlot(slot);
            if (p is { IsValid: true })
                bulletDamage.Remove(p.Handle);
        });
        foreach (string command in new[] { "css_damage_multiplier", "css_damagemultiplier" })
            AddCommand(command, "Set a numeric bullet damage multiplier for this map", (p, c) =>
                BulletDamageCommand(p, c, false)
            );
        foreach (string command in new[] { "css_damage_multiplier_all", "css_damagemultiplier_all" })
            AddCommand(command, "Set a numeric multiplier for all currently connected players", (p, c) =>
                BulletDamageCommand(p, c, true)
            );
        RegisterListener<Listeners.OnEntityTakeDamagePre>(
            (entity, info) =>
            {
                if (
                    !bulletDamage.Any
                    || (info.BitsDamageType & (DamageTypes_t.DMG_BULLET | DamageTypes_t.DMG_BUCKSHOT)) == 0
                )
                    return HookResult.Continue;
                var attacker = info.Attacker.Value;
                if (attacker is not { IsValid: true } || attacker.DesignerName != "player")
                    return HookResult.Continue;
                var player = Utilities
                    .GetPlayers()
                    .FirstOrDefault(p =>
                        p.IsValid
                        && p.PlayerPawn.Value is { IsValid: true } pawn
                        && pawn.Handle == attacker.Handle
                    );
                if (player == null)
                    return HookResult.Continue;
                float original = info.Damage,
                    scaled = BulletDamageState.Scale(
                        original,
                        (uint)info.BitsDamageType,
                        CurrentBulletMultiplier(player)
                    );
                if (scaled == original)
                    return HookResult.Continue;
                info.Damage = scaled;
                scaledBulletHits++;
                if (Server.CurrentTime - lastBulletDamageLog >= 1)
                {
                    lastBulletDamageLog = Server.CurrentTime;
                    Console.WriteLine(
                        $"[ZRTools] BULLET DAMAGE player={player.PlayerName}; target={entity.DesignerName}#{entity.Index}; original={original:F2}; scaled={scaled:F2}"
                    );
                }
                return HookResult.Continue;
            }
        );
    }
}
