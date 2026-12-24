using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Timers;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private bool autoBotsEnabled,
        autoBotsRegistered;
    private bool? autoBotsMapOverride;
    private CounterStrikeSharp.API.Modules.Timers.Timer? autoBotTimer;
    private int lastAutoHumans = -1,
        lastAutoTarget = -1;

    private void RegisterAutoBots(bool hotReload = false)
    {
        autoBotsRegistered = true;
        autoBotsEnabled = false;
        RefreshAutoBotsDefault();
        if (hotReload)
        {
            int automatic = AutoBotPopulation.WithManual(
                AutoHumanCount(),
                0,
                Config.AutoBotsPerPlayer,
                Config.AutoBotsOffset,
                Config.AutoBotsMinimum,
                Config.AutoBotsMaximum,
                Config.AutoBotsTotalPopulationLimit,
                autoBotsEnabled
            );
            foreach (var bot in Utilities.GetPlayers().Where(b => b.IsValid && b.IsBot).Skip(automatic))
                manualBots.Add(bot.Handle);
            if (manualBots.Count > 0)
            {
                AllowSpectatorBotJoining();
                Console.WriteLine($"[ZRTools] Preserved {manualBots.Count} extra bots across hot reload.");
            }
        }
        RegisterAutoBotSettings();
        AddCommandListener(
            "bot_kick",
            (player, info) =>
            {
                if (info.ArgCount == 1 && trial != null && (player == null || CanManage(player)))
                {
                    Console.WriteLine("[ZRCT] stopping trial on bot_kick");
                    StopCt();
                }
                if (info.ArgCount != 1 || (player != null && !CanManage(player)) || !autoBotsEnabled)
                    return HookResult.Continue;
                // Pause before disconnect callbacks run. Let the original command perform the kick.
                autoBotsMapOverride = false;
                ApplyAutoBots(false, issueKick: false);
                return HookResult.Continue;
            },
            HookMode.Pre
        );
        AddCommand("zr_auto_bots", "Automatic bot population: zr_auto_bots [0|1|auto]", AutoBotsCommand);
        AddCommand("css_zrautobots", "Query/toggle automatic bot population", AutoBotsCommand);
        RegisterListener<Listeners.OnClientPutInServer>(_ => Server.NextWorldUpdate(ReconcileAutoBots));
        RegisterListener<Listeners.OnClientDisconnectPost>(_ =>
        {
            if (trial is { } run)
            {
                if (++run.Departures % 8 == 1)
                    Console.WriteLine(
                        $"[ZRCT] departure count={run.Departures} at {Server.CurrentTime - run.Started:F1}s stage={run.Stage}, quota={ConVar<int>.Find("bot_quota")?.Value}, mode={ConVar<string>.Find("bot_quota_mode")?.Value}, join={ConVar<bool>.Find("bot_join_after_player")?.Value}"
                    );
                return;
            }
            Server.NextWorldUpdate(ReconcileAutoBots);
        });
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            ResetManualBots();
            InvalidateRouteTools();
            lastAutoHumans = lastAutoTarget = -1;
            Server.NextWorldUpdate(ReconcileAutoBots);
        });
        RegisterListener<Listeners.OnMapEnd>(() =>
        {
            autoBotsMapOverride = null;
            ResetManualBots();
        });
        autoBotTimer = AddTimer(1, ReconcileAutoBots, TimerFlags.REPEAT);
    }

    private int AutoHumanCount() =>
        Utilities
            .GetPlayers()
            .Count(p =>
                p.IsValid
                && !p.IsBot
                && !p.IsHLTV
                && p.SteamID != 0
                && p.Connected == PlayerConnectedState.Connected
            );

    private void AutoBotsCommand(CCSPlayerController? player, CommandInfo info)
    {
        if (player != null && !CanManage(player))
        {
            info.ReplyToCommand(ChatText.Error("You do not have permission to change auto bots."));
            return;
        }
        if (info.ArgCount > 1)
        {
            if (trial != null)
            {
                info.ReplyToCommand(
                    ChatText.AdminError("Stop the bot test before changing automatic population.")
                );
                return;
            }
            string value = info.GetArg(1).ToLowerInvariant();
            if (value is not ("0" or "1" or "true" or "false" or "auto"))
            {
                info.ReplyToCommand(
                    (player == null ? "" : ChatText.AdminPrefix) + "Usage: zr_auto_bots [0|1|auto]"
                );
                return;
            }
            if (value == "auto")
            {
                autoBotsMapOverride = null;
                RefreshAutoBotsDefault();
                ReconcileAutoBots();
            }
            else
                SetAutoBots(value is "1" or "true");
        }
        int humans = AutoHumanCount();
        info.ReplyToCommand(
            (player == null ? "[ZRTools] " : ChatText.AdminPrefix)
                + $"zr_auto_bots={(autoBotsEnabled ? 1 : 0)}; humans={humans}; target_bots={DesiredBotTarget(humans)}; manual_bots={manualBots.Count}; automatic_max={(Config.AutoBotsMaximum == 0 ? "unlimited" : Config.AutoBotsMaximum.ToString())}; automatic_population_cap={(Config.AutoBotsTotalPopulationLimit == 0 ? "unlimited" : Config.AutoBotsTotalPopulationLimit.ToString())}; mode={(trial != null ? "trial" : autoBotsMapOverride.HasValue ? "override" : "map-default")}; route_points={CurrentRoutePoints().Length}"
        );
    }

    private void SetAutoBots(bool enabled)
    {
        if (trial != null)
            return;
        autoBotsMapOverride = enabled;
        ApplyAutoBots(enabled);
        ReconcileAutoBots();
    }

    private void RefreshAutoBotsDefault()
    {
        if (trial != null)
            return;
        ApplyAutoBots(
            AutoBotPopulation.Enabled(
                Config.AutoBotsDefaultMode == "route",
                Config.AutoBotsEnabled,
                CurrentRoutePoints().Length,
                autoBotsMapOverride
            )
        );
    }

    private void ApplyAutoBots(bool enabled, bool issueKick = true)
    {
        if (autoBotsEnabled == enabled)
            return;
        bool wasEnabled = autoBotsEnabled;
        autoBotsEnabled = enabled;
        lastAutoHumans = lastAutoTarget = -1;
        if (!enabled && wasEnabled)
        {
            ResetManualBots();
            Server.ExecuteCommand("bot_quota 0");
            if (issueKick)
                Server.ExecuteCommand("bot_kick");
        }
        Console.WriteLine($"[ZRTools] Automatic bot population {(enabled ? "enabled" : "disabled")}.");
    }

    private object AutoBotsMenu(CCSPlayerController admin)
    {
        var menu = api!.CreateMenuWithBack(
            $"Automatic bots: {(autoBotsEnabled ? "ON" : "OFF")}",
            "zr_tools",
            admin
        );
        if (trial != null)
        {
            api.AddMenuOption(menu, "Paused during bot test", _ => { }, true);
            return menu;
        }
        int humans = AutoHumanCount(),
            target = DesiredBotTarget(humans);
        api.AddMenuOption(
            menu,
            $"Humans: {humans}; target bots: {target}; manual extras: {manualBots.Count}; automatic max: {(Config.AutoBotsMaximum == 0 ? "unlimited" : Config.AutoBotsMaximum.ToString())}",
            _ => { },
            true
        );
        api.AddMenuOption(menu, autoBotsEnabled ? "Disable and remove bots" : "Enable automatic bots", p =>
        {
            if (!CanManage(p))
                return;
            SetAutoBots(!autoBotsEnabled);
            api.OpenMenu(AutoBotsMenu(p), p);
        });
        api.AddMenuOption(menu, "Use map default", p =>
        {
            if (!CanManage(p) || trial != null)
                return;
            autoBotsMapOverride = null;
            RefreshAutoBotsDefault();
            ReconcileAutoBots();
            api.OpenMenu(AutoBotsMenu(p), p);
        });
        return menu;
    }

    private void ReconcileAutoBots()
    {
        if (trial != null || AppDomain.CurrentDomain.GetData("Nvm.ZRTools.SoloTrial") is true)
            return;
        RefreshAutoBotsDefault();
        if (!ready || spawningBot)
            return;
        PruneManualBots();
        if (AutoHumanCount() == 0 && manualBots.Count > 0)
            RemoveUnattendedManualBots();
        if (!autoBotsEnabled)
            return;
        int humans = AutoHumanCount(),
            target = DesiredBotTarget(humans);
        var quota = ConVar<int>.Find("bot_quota");
        if (quota == null)
            return;
        if (ConVar<string>.Find("bot_quota_mode") is { } mode && mode.Value != "normal")
            mode.Value = "normal";
        if (ConVar<string>.Find("bot_join_team") is { } join && join.Value != BotJoinTeam)
            join.Value = BotJoinTeam;
        if (quota.Value != target)
            quota.Value = target;
        if (humans != lastAutoHumans || target != lastAutoTarget)
        {
            Console.WriteLine(
                $"[ZRTools] AUTO BOTS humans={humans}; target={target}; actual={Utilities.GetPlayers().Count(p => p.IsBot)}; automatic_max={(Config.AutoBotsMaximum == 0 ? "unlimited" : Config.AutoBotsMaximum.ToString())}"
            );
            lastAutoHumans = humans;
            lastAutoTarget = target;
        }
    }

    private void StopAutoBots(bool hotReload = false)
    {
        autoBotTimer?.Kill();
        ResetManualBots();
        if (!hotReload && autoBotsEnabled && ConVar<int>.Find("bot_quota") is { } quota)
            quota.Value = 0;
        autoBotsEnabled = false;
        autoBotsRegistered = false;
    }
}
