using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    // The single-bot test owns the quota and initial placement only. The regular
    // route loop chooses edges and performs every movement, including recovery.
    private sealed class SoloTrial(RouteGraph graph, string mode, string team, bool join)
    {
        public readonly GraphPoint Start = graph.Points[0];
        public readonly string Mode = mode,
            Team = team;
        public readonly bool Join = join;
        public readonly float Started = Server.CurrentTime;
        public CCSPlayerController? Bot;
    }

    private SoloTrial? soloTrial;

    private void RegisterSavedRoute()
    {
        AddCommand("css_zrnavroute", "Test the active graph with one bot", (player, info) =>
        {
            if (player != null && !AdminManager.PlayerHasPermissions(player, Config.AdminPermission))
                return;
            if (soloTrial != null)
            {
                info.ReplyToCommand("Route already running. !zrnavstop cancels it.");
                return;
            }
            if (!Config.EnableAutomaticSavedRoutes || !_moveToReady || !NavMem.Ready)
            {
                info.ReplyToCommand("Automatic navigation unavailable.");
                return;
            }
            if (
                ConVar<int>.Find("bot_quota")?.Value != 0
                || Utilities.GetPlayers().Any(p => p.IsBot)
                || AppDomain.CurrentDomain.GetData("Nvm.ZRTools.Trial") is true
            )
            {
                info.ReplyToCommand("Stop the bot test and clear existing bots first.");
                return;
            }
            sampledThisUpdate = false;
            if (ReadAutomaticPoints() is not { } graph)
            {
                info.ReplyToCommand("Need a valid graph with at least two waypoints.");
                return;
            }
            if (
                ConVar<string>.Find("bot_quota_mode") is not { } mode
                || ConVar<string>.Find("bot_join_team") is not { } team
                || ConVar<bool>.Find("bot_join_after_player") is not { } join
            )
                return;
            soloTrial = new(graph, mode.Value, team.Value, join.Value);
            AppDomain.CurrentDomain.SetData("Nvm.ZRTools.SoloTrial", true);
            mode.Value = "normal";
            team.Value = "T";
            join.Value = false;
            Server.ExecuteCommand("bot_quota 1");
            info.ReplyToCommand("Starting at waypoint #1 with normal navigation. !zrnavstop cancels.");
        });
    }

    private void UpdateSoloTrial()
    {
        if (soloTrial is not { } run)
            return;
        var bots = Utilities.GetPlayers().Where(p => p.IsBot).ToArray();
        float elapsed = Server.CurrentTime - run.Started;
        if (bots.Length > 1 || elapsed >= Config.RouteTimeoutSeconds)
        {
            EndRoute();
            return;
        }
        if (run.Bot == null)
        {
            if (
                bots.FirstOrDefault() is not { IsValid: true, TeamNum: 2 } bot
                || bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
                || pawn.Bot == null
            )
            {
                if (elapsed > 10)
                    EndRoute();
                return;
            }
            run.Bot = bot;
            pawn.Teleport(
                new Vector(run.Start.X, run.Start.Y, run.Start.Z),
                new QAngle(0, 0, 0),
                new Vector(0, 0, 0)
            );
            return;
        }
        if (
            !run.Bot.IsValid
            || run.Bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } current
            || !automaticRoutes.TryGetValue(current.Handle, out var route)
            || route.Finished
            || Server.CurrentTime - route.LastProgress >= Config.WaypointTimeoutSeconds
        )
            EndRoute();
    }

    private void EndRoute()
    {
        if (soloTrial is not { } run)
            return;
        soloTrial = null;
        AppDomain.CurrentDomain.SetData("Nvm.ZRTools.SoloTrial", null);
        if (ConVar<string>.Find("bot_quota_mode") is { } mode)
            mode.Value = run.Mode;
        if (ConVar<string>.Find("bot_join_team") is { } team)
            team.Value = run.Team;
        if (ConVar<bool>.Find("bot_join_after_player") is { } join)
            join.Value = run.Join;
        if (run.Bot == null || Config.RemoveRouteBotOnFinish)
        {
            int remaining = Utilities
                .GetPlayers()
                .Count(b => b.IsBot && run.Bot is { IsValid: true } && b.Handle != run.Bot.Handle);
            Server.ExecuteCommand($"bot_quota {remaining}");
        }
        Console.WriteLine("[ZRNavigation] Single-bot test ended.");
    }
}
