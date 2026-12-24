using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Timers;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private int autoInfiniteAmmoThreshold;
    private bool autoAmmoRegistered,
        autoAmmoMapChanging;
    private int? autoAmmoPrevious,
        autoAmmoApplied;
    private CounterStrikeSharp.API.Modules.Timers.Timer? autoAmmoTimer;

    private (int Humans, int Zombies) AliveAmmoPopulation()
    {
        int humans = 0,
            zombies = 0;
        foreach (var p in Utilities.GetPlayers())
        {
            if (!p.IsValid || p.IsHLTV || p.PlayerPawn.Value is not { IsValid: true, LifeState: 0 })
                continue;
            if (p.TeamNum == 3)
                humans++;
            else if (p.TeamNum == 2)
                zombies++;
        }
        return (humans, zombies);
    }

    private void RestoreAutomaticAmmo()
    {
        var setting = ConVar<int>.Find("sv_infinite_ammo");
        if (setting != null && autoAmmoPrevious.HasValue && setting.Value == autoAmmoApplied)
            setting.Value = autoAmmoPrevious.Value;
        autoAmmoPrevious = autoAmmoApplied = null;
    }

    private void SetAutoInfiniteAmmoThreshold(int value)
    {
        autoInfiniteAmmoThreshold = value;
        if (value == 0)
            RestoreAutomaticAmmo();
        else
            EvaluateAutoInfiniteAmmo();
    }

    private void EvaluateAutoInfiniteAmmo()
    {
        if (!autoAmmoRegistered || !ready || autoAmmoMapChanging || autoInfiniteAmmoThreshold == 0)
            return;
        var setting = ConVar<int>.Find("sv_infinite_ammo");
        if (setting == null)
            return;
        var count = AliveAmmoPopulation();
        int desired = AutoInfiniteAmmoPolicy.Enabled(autoInfiniteAmmoThreshold, count.Humans, count.Zombies)
            ? 1
            : 0;
        autoAmmoPrevious ??= setting.Value;
        if (setting.Value != desired)
        {
            setting.Value = desired;
            Server.PrintToChatAll(
                ChatText.Prefix
                    + $"Automatic no-reload ammo {(desired == 1 ? "ON" : "OFF")} ({count.Humans} humans / {count.Zombies} zombies)."
            );
            Console.WriteLine(
                $"[ZRTools] AUTO AMMO threshold={autoInfiniteAmmoThreshold}; humans={count.Humans}; zombies={count.Zombies}; sv_infinite_ammo={desired}; server_wide=True"
            );
        }
        autoAmmoApplied = desired;
    }

    private void AutoInfiniteAmmoCommand(CCSPlayerController? admin, CommandInfo info)
    {
        if (admin != null && !CanSetBulletDamage(admin))
        {
            info.ReplyToCommand(ChatText.Error("You need @css/cheats."));
            return;
        }
        if (info.ArgCount > 2)
        {
            info.ReplyToCommand(
                (admin == null ? "" : ChatText.AdminPrefix) + "Usage: zr_auto_infinite_ammo [0..64|status]"
            );
            return;
        }
        if (info.ArgCount == 2 && info.GetArg(1) != "status")
        {
            if (!int.TryParse(info.GetArg(1), out int value) || value < 0 || value > 64)
            {
                info.ReplyToCommand(
                    (admin == null ? "" : ChatText.AdminPrefix)
                        + "Usage: zr_auto_infinite_ammo [0..64|status]; 0 disables automatic control."
                );
                return;
            }
            SetAutoInfiniteAmmoThreshold(value);
        }
        var count = AliveAmmoPopulation();
        info.ReplyToCommand(
            (admin == null ? "[ZRTools] " : ChatText.AdminPrefix)
                + $"zr_auto_infinite_ammo={autoInfiniteAmmoThreshold}; alive_humans={count.Humans}; alive_zombies={count.Zombies}; ratio_met={AutoInfiniteAmmoPolicy.Enabled(autoInfiniteAmmoThreshold, count.Humans, count.Zombies)}; sv_infinite_ammo={ConVar<int>.Find("sv_infinite_ammo")?.Value}; server_wide=True"
        );
    }

    private void RegisterAutoInfiniteAmmo()
    {
        autoAmmoRegistered = true;
        autoInfiniteAmmoThreshold = Config.AutoInfiniteAmmoThreshold;
        foreach (
            string name in new[]
            {
                "zr_auto_infinite_ammo",
                "css_zr_auto_infinite_ammo",
                "css_zrautoinfiniteammo",
            }
        )
            AddCommand(
                name,
                "Automatic no-reload ammo threshold: 0 disables, 1..64 zombies per alive human",
                AutoInfiniteAmmoCommand
            );
        RegisterEventHandler<EventPlayerDeath>(
            (e, i) =>
            {
                Server.NextWorldUpdate(EvaluateAutoInfiniteAmmo);
                return HookResult.Continue;
            }
        );
        RegisterEventHandler<EventPlayerSpawn>(
            (e, i) =>
            {
                Server.NextWorldUpdate(EvaluateAutoInfiniteAmmo);
                return HookResult.Continue;
            }
        );
        RegisterEventHandler<EventPlayerTeam>(
            (e, i) =>
            {
                Server.NextWorldUpdate(EvaluateAutoInfiniteAmmo);
                return HookResult.Continue;
            }
        );
        RegisterEventHandler<EventRoundStart>(
            (e, i) =>
            {
                Server.NextWorldUpdate(EvaluateAutoInfiniteAmmo);
                return HookResult.Continue;
            }
        );
        RegisterListener<Listeners.OnClientDisconnectPost>(_ =>
            Server.NextWorldUpdate(EvaluateAutoInfiniteAmmo)
        );
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            autoAmmoMapChanging = false;
            Server.NextWorldUpdate(EvaluateAutoInfiniteAmmo);
        });
        RegisterListener<Listeners.OnMapEnd>(() => autoAmmoMapChanging = true);
        autoAmmoTimer = AddTimer(.5f, EvaluateAutoInfiniteAmmo, TimerFlags.REPEAT);
    }

    private void StopAutoInfiniteAmmo()
    {
        autoAmmoTimer?.Kill();
        autoAmmoRegistered = false;
        RestoreAutomaticAmmo();
    }
}
