using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Memory.DynamicFunctions;
using CounterStrikeSharp.API.Modules.Utils;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private bool spawningBot;
    private bool awaitingInitialInfection;
    private string BotJoinTeam => awaitingInitialInfection ? "CT" : "T";
    private PinnedFunction? botSpawn;

    private object SpawnBotMenu(CCSPlayerController admin)
    {
        var menu = api!.CreateMenuWithBack("Spawn zombie bot", "zr_tools", admin);
        api.AddMenuOption(menu, "Spawn at my crosshair", SpawnBot, spawningBot);
        return menu;
    }

    private object FollowBotMenu(CCSPlayerController admin)
    {
        if (CanManage(admin))
            EditAtAim(admin, ToggleBotFollow);
        return ReopenToolsMenu(admin);
    }

    private void ToggleBotFollow(CCSPlayerController admin)
    {
        if (!CanManage(admin))
            return;
        if (trial != null || ctArmed || AppDomain.CurrentDomain.GetData("Nvm.ZRTools.SoloTrial") is true)
        {
            admin.PrintToChat(ChatText.AdminError("Stop the bot test first."));
            return;
        }
        if (admin.TeamNum is not (2 or 3) || admin.PlayerPawn.Value is not { IsValid: true, LifeState: 0 })
        {
            admin.PrintToChat(ChatText.AdminError("Spawn alive before asking a bot to follow you."));
            return;
        }
        if (BotFollowers.Active is not { } followers)
        {
            admin.PrintToChat(ChatText.AdminError("Bot navigation is unavailable."));
            return;
        }
        var view = GetRouteAimView(admin);
        var hit = Trace.TraceShape(view.Eye, view.Angles, view.Pawn, placementCollision).HitEntity();
        var bot = hit.IsValid
            ? Utilities
                .GetPlayers()
                .FirstOrDefault(p =>
                    p.IsBot
                    && p.TeamNum is 2 or 3
                    && p.PlayerPawn.Value is { IsValid: true, LifeState: 0 } pawn
                    && pawn.Handle == hit.Handle
                )
            : null;
        if (bot == null)
        {
            admin.PrintToChat(ChatText.AdminError("Aim directly at a living bot."));
            return;
        }
        bool active = BotFollowers.Toggle(followers, bot.PlayerPawn.Raw, admin.PlayerPawn.Raw);
        string action = active ? "is following you. Aim at it and toggle again to release." : "released.";
        admin.PrintToChat($"{ChatText.AdminPrefix}{ChatText.Player(bot.PlayerName)} {action}");
    }

    private object KickBotMenu(CCSPlayerController admin)
    {
        var menu = api!.CreateMenuWithBack("Kick bots", "zr_tools", admin);
        if (!CanManage(admin))
            return menu;
        if (trial != null)
        {
            api.AddMenuOption(menu, "Stop the bot test first", _ => { }, true);
            return menu;
        }
        var bots = Utilities.GetPlayers().Where(p => p.IsBot).ToArray();
        if (bots.Length == 0)
            api.AddMenuOption(menu, "No bots on server", _ => { }, true);
        foreach (var bot in bots)
            api.AddMenuOption(menu, bot.PlayerName, p =>
            {
                if (!CanManage(p) || trial != null || !bot.IsValid || !bot.IsBot || bot.UserId is not int id)
                    return;
                manualBots.Remove(bot.Handle);
                Server.ExecuteCommand($"kickid {id}");
                Server.ExecuteCommand(
                    $"bot_quota {Math.Max(0, Utilities.GetPlayers().Count(b => b.IsBot) - 1)}"
                );
                p.PrintToChat($"{ChatText.AdminPrefix}Kicked bot {ChatText.Player(bot.PlayerName)}.");
            });
        if (bots.Length > 0)
            api.AddMenuOption(menu, "Kick all bots", p =>
            {
                if (!CanManage(p) || trial != null)
                    return;
                if (autoBotsEnabled)
                    SetAutoBots(false);
                ResetManualBots();
                Server.ExecuteCommand("bot_kick");
                Server.ExecuteCommand("bot_quota 0");
                p.PrintToChat(ChatText.AdminPrefix + "All bots kicked.");
            });
        return menu;
    }

    private void SpawnBot(CCSPlayerController admin)
    {
        if (!CanManage(admin) || spawningBot)
            return;
        if (trial != null)
        {
            admin.PrintToChat(ChatText.AdminError("Stop the bot test first."));
            return;
        }
        if (!ready)
        {
            admin.PrintToChat(ChatText.AdminError("ZR Tools is not ready yet."));
            return;
        }
        RouteAimView view;
        Vector destination;
        try
        {
            view = GetRouteAimView(admin);
            destination = FitRoutePoint(view, AimFloor(view));
        }
        catch (Exception e)
        {
            admin.PrintToChat(ChatText.AdminError(e.Message));
            return;
        }
        var existing = Utilities.GetPlayers().Where(p => p.IsBot).Select(p => p.Handle).ToHashSet();
        string map = Server.MapName;
        float yaw = view.Angles.Y;
        // Increase quota once; the automatic controller preserves this manual extra after success.
        spawningBot = true;
        AllowSpectatorBotJoining();
        Server.ExecuteCommand("bot_quota_mode normal");
        Server.ExecuteCommand($"bot_join_team {BotJoinTeam}");
        Server.ExecuteCommand($"bot_quota {existing.Count + 1}");
        int attempts = 0;
        bool triedRespawn = false;
        CCSPlayerController? requested = null;
        CounterStrikeSharp.API.Modules.Timers.Timer? timer = null;
        timer = AddTimer(
            .1f,
            () =>
            {
                if (!ready || Server.MapName != map)
                {
                    if (requested is { IsValid: true })
                        manualBots.Remove(requested.Handle);
                    spawningBot = false;
                    timer?.Kill();
                    return;
                }
                var bot = requested is { IsValid: true }
                    ? requested
                    : Utilities.GetPlayers().FirstOrDefault(p => p.IsBot && !existing.Contains(p.Handle));
                if (bot is { IsValid: true })
                {
                    requested = bot;
                    manualBots.Add(bot.Handle);
                }
                if (
                    bot is { IsValid: true }
                    && bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 }
                    && attempts >= 8
                    && !triedRespawn
                )
                {
                    triedRespawn = true;
                    debugWinGuard.Run(() => bot.Respawn());
                }
                if (bot?.PlayerPawn.Value is { IsValid: true, LifeState: 0 } bp)
                {
                    if (!awaitingInitialInfection)
                        debugWinGuard.Run(() => infect!.Invoke(bot.Handle, bot.Handle, true));
                    else if (bot.TeamNum == 2)
                        debugWinGuard.Run(() => cure!.Invoke(bot.Handle));
                    bp.Teleport(destination, new QAngle(0, yaw, 0), new Vector(0, 0, 0));
                    spawningBot = false;
                    timer?.Kill();
                    if (admin.IsValid)
                        admin.PrintToChat(
                            $"{ChatText.AdminPrefix}Spawned bot {ChatText.Player(bot.PlayerName)} at your crosshair ({(awaitingInitialInfection ? "human until initial infection" : "zombie")})."
                        );
                    Console.WriteLine(
                        $"[ZRTools] Admin {admin.SteamID} spawned bot {bot.PlayerName} at {destination.X},{destination.Y},{destination.Z} on {map}."
                    );
                }
                else if (++attempts >= 50)
                {
                    if (requested is { IsValid: true })
                    {
                        manualBots.Remove(requested.Handle);
                        if (requested.UserId is int id)
                            Server.ExecuteCommand($"kickid {id}");
                    }
                    spawningBot = false;
                    timer?.Kill();
                    if (autoBotsEnabled)
                        ReconcileAutoBots();
                    else
                    {
                        Server.ExecuteCommand($"bot_quota {existing.Count}");
                        PruneManualBots();
                    }
                    if (admin.IsValid)
                        admin.PrintToChat(
                            ChatText.AdminError(
                                "Bot could not spawn: check server capacity and bot settings."
                            )
                        );
                }
            },
            CounterStrikeSharp.API.Modules.Timers.TimerFlags.REPEAT
                | CounterStrikeSharp.API.Modules.Timers.TimerFlags.STOP_ON_MAPCHANGE
        );
    }

    private HookResult PreventBotCure(DynamicHook hook) => ZombieBotSpawn(hook);

    private HookResult ZombieBotSpawn(DynamicHook hook)
    {
        var p = Controller(hook.GetParam<nint>(0));
        if (!ready || p == null || !p.IsBot || IsCtActor(p) || awaitingInitialInfection)
            return HookResult.Continue;
        debugWinGuard.Run(() => infect!.Invoke(p.Handle, p.Handle, true));
        return HookResult.Handled;
    }
}
