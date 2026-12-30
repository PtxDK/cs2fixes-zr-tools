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
    private int botAdjustment;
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
                botAdjustment = 0;
                autoBotsMapOverride = false;
                ApplyAutoBots(false, issueKick: false);
                return HookResult.Continue;
            },
            HookMode.Pre
        );
        AddCommand(
            "zr_auto_bots",
            "Automatic bot population: zr_auto_bots [0|1|auto|+1|-1]",
            AutoBotsCommand
        );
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
            botAdjustment = 0;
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
            if (PopulationLocked)
            {
                info.ReplyToCommand(
                    ChatText.AdminError("Stop the bot test before changing automatic population.")
                );
                return;
            }
            string value = info.GetArg(1).ToLowerInvariant();
            if (value is "+1" or "-1")
            {
                if (AdjustBotCount(value == "+1" ? 1 : -1) is { } error)
                {
                    info.ReplyToCommand(player == null ? error : ChatText.AdminError(error));
                    return;
                }
            }
            else if (value is not ("0" or "1" or "true" or "false" or "auto"))
            {
                info.ReplyToCommand(
                    (player == null ? "" : ChatText.AdminPrefix) + "Usage: zr_auto_bots [0|1|auto|+1|-1]"
                );
                return;
            }
            else if (value == "auto")
                UseDefaultBotCount();
            else
                SetAutoBots(value is "1" or "true");
        }
        int humans = AutoHumanCount();
        int target = autoBotsEnabled ? DesiredBotTarget(humans) : ConVar<int>.Find("bot_quota")?.Value ?? 0;
        info.ReplyToCommand(
            (player == null ? "[ZRTools] " : ChatText.AdminPrefix)
                + $"zr_auto_bots={(autoBotsEnabled ? 1 : 0)}; humans={humans}; target_bots={target}; manual_bots={manualBots.Count}; adjustment={botAdjustment}; automatic_max={(Config.AutoBotsMaximum == 0 ? "unlimited" : Config.AutoBotsMaximum.ToString())}; automatic_population_cap={(Config.AutoBotsTotalPopulationLimit == 0 ? "unlimited" : Config.AutoBotsTotalPopulationLimit.ToString())}; mode={(trial != null ? "trial" : autoBotsMapOverride.HasValue ? "override" : "map-default")}; route_points={CurrentRoutePoints().Length}"
        );
    }

    private void SetAutoBots(bool enabled)
    {
        if (PopulationLocked)
            return;
        botAdjustment = 0;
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

    private void UseDefaultBotCount()
    {
        botAdjustment = 0;
        autoBotsMapOverride = null;
        RefreshAutoBotsDefault();
        ReconcileAutoBots();
    }

    private bool PopulationLocked =>
        trial != null || ctArmed || AppDomain.CurrentDomain.GetData("Nvm.ZRTools.SoloTrial") is true;

    private string? AdjustBotCount(int delta)
    {
        if (PopulationLocked)
            return "Stop the bot test first.";
        if (!ready || spawningBot)
            return "Wait for bot setup to finish.";
        if (ConVar<int>.Find("bot_quota") is not { } quota)
            return "Bot quota is unavailable.";

        PruneManualBots();
        int humans = AutoHumanCount();
        var bots = Utilities.GetPlayers().Where(p => p.IsValid && p.IsBot && !p.IsHLTV).ToArray();
        int target = autoBotsEnabled ? DesiredBotTarget(humans) : bots.Length;
        if (target != bots.Length && (delta > 0 || target < bots.Length))
            return "Wait for the previous population change to finish.";
        if (delta < 0 && target == 0)
            return "There are no bots to remove.";
        if (delta > 0 && (humans == 0 || (Server.MaxPlayers > 0 && target + humans >= Server.MaxPlayers)))
            return "A connected player and a free slot are required.";

        // Drop one reservation first. Otherwise the automatic controller can
        // replace a removed extra or subtract it twice on disconnect.
        var extra = bots.LastOrDefault(b => manualBots.Contains(b.Handle));
        if (delta < 0 && target <= bots.Length && extra?.UserId is int id)
        {
            manualBots.Remove(extra.Handle);
            Server.ExecuteCommand($"kickid {id}");
        }
        else if (autoBotsEnabled)
        {
            // The player count may have changed since the last click, clamping
            // the old adjustment at zero or the cap. Start from the current target.
            int adjustment = target + delta - DesiredBotTarget(humans, 0);
            if (DesiredBotTarget(humans, adjustment) != target + delta)
                return "The automatic population limit has been reached.";
            botAdjustment = adjustment;
        }

        if (autoBotsEnabled)
            ReconcileAutoBots();
        else
        {
            Server.ExecuteCommand("bot_quota_mode normal");
            Server.ExecuteCommand($"bot_join_team {BotJoinTeam}");
            quota.Value = target + delta;
        }
        return null;
    }

    private object AutoBotsMenu(CCSPlayerController admin)
    {
        var menu = api!.CreateMenuWithBack(
            $"Automatic bots: {(autoBotsEnabled ? "ON" : "OFF")}",
            "zr_tools",
            admin
        );
        if (PopulationLocked)
        {
            api.AddMenuOption(menu, "Paused during bot test", _ => { }, true);
            return menu;
        }
        int humans = AutoHumanCount();
        int bots = Utilities.GetPlayers().Count(p => p.IsValid && p.IsBot && !p.IsHLTV);
        int target = autoBotsEnabled
            ? DesiredBotTarget(humans)
            : ConVar<int>.Find("bot_quota")?.Value ?? bots;
        api.AddMenuOption(menu, $"Players: {humans} | Bots: {bots} | Target: {target}", _ => { }, true);

        void Adjust(CCSPlayerController p, int change)
        {
            if (!CanManage(p))
                return;
            if (AdjustBotCount(change) is { } error)
                p.PrintToChat(ChatText.AdminError(error));
            else
                p.PrintToChat(ChatText.AdminPrefix + (change > 0 ? "Adding one bot." : "Removing one bot."));
            api.OpenMenu(AutoBotsMenu(p), p);
        }

        api.AddMenuOption(menu, "Add one bot", p => Adjust(p, 1));
        api.AddMenuOption(menu, "Remove one bot", p => Adjust(p, -1));
        api.AddMenuOption(menu, autoBotsEnabled ? "Disable and remove bots" : "Enable automatic bots", p =>
        {
            if (!CanManage(p))
                return;
            SetAutoBots(!autoBotsEnabled);
            api.OpenMenu(AutoBotsMenu(p), p);
        });
        api.AddMenuOption(menu, "Use map default", p =>
        {
            if (!CanManage(p) || PopulationLocked)
                return;
            UseDefaultBotCount();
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
