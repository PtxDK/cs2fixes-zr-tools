using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private sealed record TrialSettings(
        ulong Admin,
        bool? Auto,
        int Quota,
        string Mode,
        string Team,
        bool Join
    )
    {
        public float Started = Server.CurrentTime;
        public float Next = Server.CurrentTime + 4;
        public int Stage,
            Offset,
            Departures;
        public int[]? Roster,
            StartingBots;
        public float NextReport;
        public int Target => Stage == 0 ? 0 : TrialCounts[Stage - 1];
        public int QuotaGoal => Target == 0 ? 0 : Target + Offset;
        public bool Armed,
            ContinueRecordedPickups;
        public int? HoldBefore;
        public int LimitSeconds;
        public DateTime? CompareCtVersion;
    }

    private TrialSettings? trial;
    private static readonly int[] TrialCounts = { 4, 12, 22, 31 };

    private object TrialMenu(CCSPlayerController p)
    {
        var menu = api!.CreateMenuWithBack("Bot test on current map", "zr_tools", p);
        if (!CanManage(p))
            return menu;
        if (trial != null)
        {
            api.AddMenuOption(menu, "Stop test and restore settings", a =>
            {
                if (CanManage(a) && trial != null)
                    StopCt();
            });
        }
        else
            api.AddMenuOption(menu, "Start: replace bots, 30 zombies + 1 CT", StartTrial);
        return menu;
    }

    private void StartTrial(CCSPlayerController? p)
    {
        if ((p != null && !CanManage(p)) || trial != null || pendingComparison != null)
            return;
        void Warn(string message)
        {
            Console.WriteLine("[ZRCT] " + message);
            if (p != null)
                p.PrintToChat(ChatText.AdminPrefix + message);
        }
        if (AppDomain.CurrentDomain.GetData("Nvm.ZRTools.SoloTrial") is true)
        {
            Warn("Stop the single-bot run first.");
            return;
        }
        if (!ready)
        {
            Warn("ZR Tools is not ready yet.");
            return;
        }
        if ((p != null && p.TeamNum != 1) || Utilities.GetPlayers().Any(a => !a.IsBot && a.TeamNum is 2 or 3))
        {
            Warn("Everyone must spectate before starting a bot test.");
            return;
        }
        if (ctArmed || captures.Values.Any(c => !c.Complete) || spawningBot)
        {
            Warn("Stop the current recording, playback or bot spawn first.");
            return;
        }
        if (CtSteps().Count == 0 || CurrentRoutePoints().Length == 0)
        {
            Warn("This map needs both CT markers and zombie waypoints.");
            return;
        }
        if (
            ConVar<int>.Find("bot_quota") is not { } quota
            || ConVar<string>.Find("bot_quota_mode") is not { } mode
            || ConVar<string>.Find("bot_join_team") is not { } team
            || ConVar<bool>.Find("bot_join_after_player") is not { } join
        )
        {
            Warn("Bot settings unavailable.");
            return;
        }
        // The safety hold is configured during staging, before round_start.
        // Never compare it against the previous map's last requested action.
        ctIndex = 0;
        AppDomain.CurrentDomain.SetData("Nvm.ZRTools.Trial", true);
        trial = new(p?.SteamID ?? 0, autoBotsMapOverride, quota.Value, mode.Value, team.Value, join.Value);
        Console.WriteLine(
            $"[ZRCT] menu test preparing slots={Server.MaxPlayers} spawns_ct={Utilities.FindAllEntitiesByDesignerName<CBaseEntity>("info_player_counterterrorist").Count()} spawns_t={Utilities.FindAllEntitiesByDesignerName<CBaseEntity>("info_player_terrorist").Count()}"
        );

        bool automatic = autoBotsEnabled;
        // Do not kick bots and reset the round in the same frame. CS2 can
        // still process disconnected pawns during OnPreResetRound.
        // Keep the map override intact while the trial owns population changes.
        ApplyAutoBots(false, issueKick: false);
        if (!automatic)
        {
            ResetManualBots();
            Server.ExecuteCommand("bot_quota 0");
        }
        Warn("Preparing 30 zombies and a protected CT. Stay in spectator.");
    }

    private void AdvanceTrial()
    {
        if (pendingComparison != null)
        {
            AdvanceComparison();
            return;
        }
        if (trial is not { } run)
            return;
        var players = Utilities.GetPlayers();
        var admin = players.FirstOrDefault(p => !p.IsBot && p.SteamID == run.Admin);
        var bots = players.Where(p => p.IsBot && !p.IsHLTV).ToArray();
        int humans = players.Count(p => !p.IsBot && !p.IsHLTV);
        var quota = ConVar<int>.Find("bot_quota")!;
        var mode = ConVar<string>.Find("bot_quota_mode")!;
        var team = ConVar<string>.Find("bot_join_team")!;
        var join = ConVar<bool>.Find("bot_join_after_player")!;
        string Status() =>
            $"target={run.Target} bots={bots.Length} humans={humans} quota={quota.Value} mode={mode.Value} team={team.Value} join_after_player={join.Value} armed={run.Armed}";
        void Abort(string reason)
        {
            Console.WriteLine($"[ZRCT] ABORT {reason} {Status()}");
            admin?.PrintToChat(ChatText.AdminPrefix + reason);
            StopCt();
        }
        if (run.Admin != 0 && admin == null)
        {
            Abort("Test admin disconnected.");
            return;
        }
        if (run.Admin != 0 && admin?.TeamNum != 1)
        {
            Abort("Test admin left spectator.");
            return;
        }
        if (players.Any(p => !p.IsBot && p.TeamNum is 2 or 3))
        {
            Abort("Human joined a playing team.");
            return;
        }
        float now = Server.CurrentTime;
        if (run.Armed && ctActor != null)
        {
            if (run.LimitSeconds > 0 && now - ctStart >= run.LimitSeconds)
            {
                CompleteTrial();
                return;
            }
            if (
                ctIndex >= ctSteps.Count
                && !ctAway
                && ctWeapons == null
                && (finish == null || finishTimes.Count >= 30 || now - ctDue > 90)
            )
            {
                CompleteTrial();
                return;
            }
        }
        else if (now - run.Started > 90)
        {
            Abort("Test startup timed out.");
            return;
        }
        if (now < run.Next)
            return;
        // CS2Fixes uses fill for forced teams. Do not mix normal quota with forced CT.
        if (
            run.Stage > 0
            && (
                mode.Value != "fill"
                || join.Value
                || !string.Equals(team.Value, "any", StringComparison.OrdinalIgnoreCase)
                || quota.Value != run.QuotaGoal
            )
        )
        {
            Console.WriteLine($"[ZRCT] restoring trial quota {run.QuotaGoal} after drift: {Status()}");
            mode.Value = "fill";
            join.Value = false;
            team.Value = "any";
            quota.Value = run.QuotaGoal;
            run.Roster = null;
            run.Next = now + 3;
            return;
        }
        if (now >= run.NextReport && (!run.Armed || bots.Length != run.Target))
        {
            Console.WriteLine("[ZRCT] roster " + Status());
            run.NextReport = now + 6;
        }
        var roster = bots.Select(p => p.UserId ?? -1).Order().ToArray();
        if (
            roster.Any(id => id < 0)
            || bots.Any(p => p.Connected != PlayerConnectedState.Connected || p.TeamNum is not (2 or 3))
        )
        {
            run.Roster = null;
            return;
        }
        if (run.Roster == null || !roster.SequenceEqual(run.Roster))
        {
            run.Roster = roster;
            return;
        }
        if (bots.Length != run.Target)
        {
            int adjusted = AutoBotPopulation.TrialFillQuota(run.Target, quota.Value, bots.Length, humans);
            if (adjusted != quota.Value)
            {
                Console.WriteLine($"[ZRCT] fill adjustment to {adjusted}: {Status()}");
                run.Offset = adjusted - run.Target;
                quota.Value = adjusted;
                run.Roster = null;
                run.Next = now + 3;
            }
            return;
        }
        if (run.Armed)
            return;
        run.Roster = null;
        // Require two stable roster samples before ANY round transition.
        if (CtWarmup() != false)
        {
            run.Next = now + 3;
            Server.ExecuteCommand("mp_warmup_end");
            Console.WriteLine("[ZRCT] ending warmup during bot staging");
            return;
        }
        if (run.Stage < TrialCounts.Length)
        {
            if (run.Stage == 0)
            {
                join.Value = false;
                mode.Value = "fill";
                team.Value = "any";
            }
            run.Stage++;
            quota.Value = run.QuotaGoal;
            Console.WriteLine("[ZRCT] menu test staging " + Status());
            run.Next = now + 3;
            return;
        }
        Console.WriteLine("[ZRCT] stable roster before restart " + Status());
        run.StartingBots = roster;
        run.Armed = true;
        ctArmed = true;
        ctStart = float.PositiveInfinity;
        admin?.PrintToChat(ChatText.AdminPrefix + "Test ready. Restarting this round.");
        Server.ExecuteCommand("mp_restartgame 1");
    }

    private void RestoreTrial()
    {
        if (trial is not { } run)
            return;
        AppDomain.CurrentDomain.SetData(CandidateKey, null);
        AppDomain.CurrentDomain.SetData("Nvm.ZRTools.Trial", null);
        trial = null;
        Console.WriteLine("[ZRCT] menu test restoring settings");
        var quota = ConVar<int>.Find("bot_quota")!;
        quota.Value = 0;
        ConVar<string>.Find("bot_quota_mode")!.Value = run.Mode;
        ConVar<string>.Find("bot_join_team")!.Value = run.Team;
        ConVar<bool>.Find("bot_join_after_player")!.Value = run.Join;
        autoBotsMapOverride = run.Auto;
        RefreshAutoBotsDefault();
        if (autoBotsEnabled)
            ReconcileAutoBots();
        else
            quota.Value = run.Quota;
        Utilities
            .GetPlayers()
            .FirstOrDefault(p => !p.IsBot && p.SteamID == run.Admin)
            ?.PrintToChat(ChatText.AdminPrefix + "Test stopped. Bot settings restored.");
    }
}
