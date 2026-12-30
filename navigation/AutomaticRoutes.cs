using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private readonly Dictionary<nint, AutomaticRoute> automaticRoutes = new();
    private readonly Dictionary<uint, uint> followers = new();
    private CounterStrikeSharp.API.Modules.Timers.Timer? automaticRouteTimer;
    private bool automaticMapEnding;
    private string automaticRouteError = "";

    private void RegisterAutomaticRoutes()
    {
        RegisterBreakableDiagnostics();
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            automaticMapEnding = false;
            decks.Clear();
            ClearSwimming();
            ClearBreakables();
            automaticRoutes.Clear();
            automaticRouteError = "";
        });
        RegisterListener<Listeners.OnMapEnd>(() =>
        {
            automaticMapEnding = true;
            followers.Clear();
            followTrails.Clear();
            ClearSwimming();
            ClearBreakables();
            automaticRoutes.Clear();
        });
        RegisterEventHandler<EventPlayerSpawn>((e, _) => ForgetRoute(e.Userid, "spawn"));
        RegisterEventHandler<EventPlayerTeam>((e, _) => ForgetRoute(e.Userid, "team-change"));
        RegisterEventHandler<EventPlayerHurt>(
            (e, i) =>
            {
                var bot = e.Userid;
                if (
                    bot is { IsValid: true, IsBot: true, TeamNum: 2 or 3 }
                    && bot.PlayerPawn.Value is { IsValid: true } pawn
                    && automaticRoutes.TryGetValue(pawn.Handle, out var route)
                )
                {
                    route.LastDamage = Server.CurrentTime;
                    if (
                        e.DmgHealth >= 100
                        && pawn.AbsOrigin is { } pos
                        && e.Attacker is not { IsValid: true }
                    )
                    {
                        if (
                            route.LiftTarget != route.Cursor.TargetIndex
                            || route.LastDamage - route.LiftHitAt >= 3
                        )
                        {
                            route.LiftTarget = route.Cursor.TargetIndex;
                            route.LiftBaseZ = pos.Z;
                            route.LiftHitAt = route.LastDamage;
                        }
                    }
                    if (Server.CurrentTime - route.LastDiagnostic >= 1)
                    {
                        route.LastDiagnostic = Server.CurrentTime;
                        Console.WriteLine(
                            $"[ZRNavigation] AUTO HURT bot={bot.PlayerName}; damage={e.DmgHealth}; point={route.Stage + 1}; pursuing={route.Pursuing}; position={pawn.AbsOrigin}; task={TaskName(NavMem.ReadInt(pawn.Bot!.Handle, NavMem.Task))}"
                        );
                    }
                }
                return HookResult.Continue;
            }
        );
        automaticRouteTimer = AddTimer(.25f, TickAutomaticRoutes, TimerFlags.REPEAT);
    }

    // Controllers survive a respawn, pawn handles may change.
    private HookResult ForgetRoute(CCSPlayerController? bot, string reason)
    {
        if (bot is not { IsValid: true, IsBot: true })
            return HookResult.Continue;
        var keys = automaticRoutes
            .Where(pair => pair.Value.Bot.Handle == bot.Handle)
            .Select(pair => pair.Key)
            .ToArray();
        foreach (var key in keys)
            automaticRoutes.Remove(key);
        Console.WriteLine($"[ZRNavigation] AUTO RESET bot={bot.PlayerName}; reason={reason}");
        return HookResult.Continue;
    }

    // One immutable graph per update, even if a whole wave spawns together.
    // Existing cursors retain their graph until respawn or a position jump.
    private RouteGraph? sampledGraph;
    private bool sampledThisUpdate;
    private string? trialRoute;
    private bool reportCandidateLoad;

    private RouteGraph? ReadAutomaticPoints()
    {
        if (sampledThisUpdate)
            return sampledGraph;
        sampledThisUpdate = true;
        sampledGraph = null;
        try
        {
            string file = Path.GetFullPath(
                Path.Combine(
                    ModuleDirectory,
                    "../../configs/plugins/ZRTools/routes",
                    Server.MapName + ".draft.json"
                )
            );
            if (trialRoute == null && !File.Exists(file))
                return null;
            var graph = RouteGraph.Parse(trialRoute ?? File.ReadAllText(file), Server.MapName);
            if (reportCandidateLoad)
            {
                Console.WriteLine("[ZRNavigation] Candidate graph loaded for staged trial");
                reportCandidateLoad = false;
            }
            sampledGraph = graph.Points.Length < 2 ? null : graph;
            return sampledGraph;
        }
        catch (Exception e)
        {
            if (automaticRouteError != e.Message)
            {
                Console.WriteLine("[ZRNavigation] AUTO route unavailable: " + e.Message);
                automaticRouteError = e.Message;
            }
            return null;
        }
    }

    private void TickAutomaticRoutes()
    {
        if (automaticMapEnding || !Config.EnableAutomaticSavedRoutes || !_moveToReady || !NavMem.Ready)
            return;
        string? active = AppDomain.CurrentDomain.GetData("Nvm.ZRTools.TrialRoute") as string;
        if (!ReferenceEquals(active, trialRoute))
        {
            // An abort can leave a pawn alive. Do not retain candidate
            // cursors after restoring normal bot population.
            automaticRoutes.Clear();
            trialRoute = active;
            reportCandidateLoad = active != null;
        }
        sampledThisUpdate = false;
        UpdateSoloTrial();
        var live = new HashSet<nint>();
        var players = Utilities.GetPlayers();
        if (followers.Count != 0)
        {
            if (
                soloTrial != null
                || trialRoute != null
                || AppDomain.CurrentDomain.GetData("Nvm.ZRTools.CTActor") != null
            )
                followers.Clear();
            else
                Nvm.ZRTools.BotFollowers.Prune(
                    followers,
                    players
                        .Where(p =>
                            p.TeamNum is 2 or 3 && p.PlayerPawn.Value is { IsValid: true, LifeState: 0 }
                        )
                        .Select(p => p.PlayerPawn.Raw)
                        .ToHashSet()
                );
        }
        foreach (var key in followTrails.Keys)
            if (!followers.ContainsKey(key))
                followTrails.Remove(key);
        foreach (var bot in players.Where(p => p.IsBot && p.TeamNum is 2 or 3))
        {
            if (soloTrial is { Bot: null })
                continue;
            if (
                AppDomain.CurrentDomain.GetData("Nvm.ZRTools.CTActor") is nint ctHandle
                && ctHandle == bot.Handle
            )
                continue;
            if (
                bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
                || pawn.Bot == null
                || pawn.AbsOrigin == null
            )
                continue;
            live.Add(pawn.Handle);
            var origin = pawn.AbsOrigin;
            float now = Server.CurrentTime;
            if (
                automaticRoutes.TryGetValue(pawn.Handle, out var route)
                && (!route.Bot.IsValid || route.Bot.Handle != bot.Handle)
            )
            {
                automaticRoutes.Remove(pawn.Handle);
                route = null;
            }
            if (followers.Count != 0 && followers.TryGetValue(bot.PlayerPawn.Raw, out var leader))
            {
                var admin = players.FirstOrDefault(p => !p.IsBot && p.PlayerPawn.Raw == leader);
                if (admin?.PlayerPawn.Value is { IsValid: true, LifeState: 0, AbsOrigin: { } goal } player)
                {
                    if (route != null)
                    {
                        ClearTraversalAfterDrop(route, pawn);
                        automaticRoutes.Remove(pawn.Handle);
                    }
                    FollowAdmin(bot, pawn, player, goal, now);
                    continue;
                }
                followers.Remove(bot.PlayerPawn.Raw);
            }
            if (route == null)
            {
                cornerInputs.Remove(pawn.Handle);
                var graph = ReadAutomaticPoints();
                if (graph == null)
                    continue;
                LocateDecks(graph, pawn);
                int nearest = graph.Nearest(origin.X, origin.Y, origin.Z);
                var points = graph.Points.Select(q => new Vector(q.X, q.Y, q.Z)).ToArray();
                route = new()
                {
                    Bot = bot,
                    Points = points,
                    Graph = graph,
                    Inclined = RouteTerrain.InclinedClimbs(graph),
                    Cursor = new GraphCursor(graph, nearest),
                    LastProgress = now,
                    LastIssue = -100,
                };
                automaticRoutes[pawn.Handle] = route;
                Console.WriteLine(
                    $"[ZRNavigation] AUTO BEGIN bot={bot.PlayerName}; point={nearest + 1}; points={points.Length}; team={bot.TeamNum}; no_teleport=True"
                );
            }

            route.Bot = bot;
            UpdateBotRoute(route, pawn, origin, now);
        }
        foreach (var key in automaticRoutes.Keys.Where(k => !live.Contains(k)).ToArray())
            automaticRoutes.Remove(key);
        foreach (var key in attackPointRuns.Keys.Where(k => !live.Contains(k)).ToArray())
            attackPointRuns.Remove(key);
        foreach (var key in breakableInputs.Keys.Where(k => !live.Contains(k)).ToArray())
        {
            breakableInputs.Remove(key);
            breakableLogTimes.Remove(key);
        }
        foreach (var key in swimmingInputs.Keys.Where(k => !live.Contains(k)).ToArray())
        {
            swimmingInputs.Remove(key);
            swimmingLogTimes.Remove(key);
        }
    }

    // Each early return means a specific action owns this sample. Pursuit and
    // posture are modifiers: reaching a waypoint while chasing still counts.
    private void UpdateBotRoute(AutomaticRoute route, CCSPlayerPawn pawn, Vector origin, float now)
    {
        if (UpdatePositionJump(route, pawn, now) || TryRecoverFall(route, pawn, now))
            return;
        if (FollowOpenPassage(route, pawn, origin, now))
            return;
        ProbeClimbClearance(route, pawn, now);
        if (UpdateWaitPoint(route, pawn, now))
            return;
        UpdateLadderProgress(route, pawn, origin, now);
        if (WaitingForRecoveryPoint(route, pawn, origin, now))
            return;
        // A retry can re-anchor to takeoff before AdvanceWaypoint sees the
        // missing box. Probe the landing while the cursor still points at it.
        bool crouchLanding =
            !route.Finished
            && route.Traversal[route.Cursor.Stage].Movement == "crouch"
            && route.Cursor.LastReached >= 0
            && route.Traversal[route.Cursor.LastReached].Movement == "jump";
        if (crouchLanding)
            RedirectMissingLanding(route, pawn, origin, now, jumpSequences.ContainsKey(pawn.Handle));
        if (UpdateBoxRetry(route, pawn, now))
            return;

        var leg = (route.Cursor.LastReached, route.Cursor.TargetIndex, route.Finished, route.Pursuing);
        UpdatePosture(route, pawn, origin, now);
        if (UpdateAttackPointRoute(route, pawn, now))
            return;
        bool wasPursuing = route.Pursuing;
        UpdatePursuit(route, pawn, origin, now);
        if (GuideHill(route, pawn, now))
            return;

        AdvanceWaypoint(route, pawn, origin, now);
        // Taking a locked exit cancels pursuit immediately, even at a junction.
        if (route.Cursor.RouteLocked)
        {
            route.LastVisible = -100;
            route.HasEnemyPosition = false;
            if (route.Pursuing)
                route.LastIssue = -100;
            route.Pursuing = false;
        }

        // Preserve the sampled steering decision unless the leg changed.
        if (leg != (route.Cursor.LastReached, route.Cursor.TargetIndex, route.Finished, route.Pursuing))
            UpdatePosture(route, pawn, origin, now);
        if (TryObstacleRetry(route, pawn, origin, now))
            return;
        UpdateCornerSteering(route, pawn, now);
        if (route.Finished)
            route.LadderActive = false;
        if (CanRecoverOnGround(pawn.Handle))
            CheckGroundRouteRecovery(route, pawn, now);
        UpdateSwimming(route, pawn, now, route.Pursuing);
        UpdateBreakableAttack(route, pawn, now);
        CorrectZombieGoal(route, pawn, now, route.Pursuing);
        if (!route.Finished && !route.Pursuing)
            IssueRouteGoal(route, pawn, now, wasPursuing);
    }

    private bool CanRecoverOnGround(nint handle) =>
        !cornerInputs.ContainsKey(handle)
        && !crouchInputs.ContainsKey(handle)
        && !breakableInputs.ContainsKey(handle)
        && !jumpSequences.ContainsKey(handle);

    private void UpdatePosture(AutomaticRoute route, CCSPlayerPawn pawn, Vector origin, float now)
    {
        route.SlowWalking = RouteSlow.Required(
            route.Graph,
            route.Cursor.LastReached,
            route.Cursor.TargetIndex,
            route.Finished,
            origin.X,
            origin.Y,
            origin.Z
        );
        UpdateCrouchRoute(route, pawn, now);
    }

    private void UpdateLadderProgress(AutomaticRoute route, CCSPlayerPawn pawn, Vector origin, float now)
    {
        var bot = route.Bot;
        if (pawn.MoveType == MoveType_t.MOVETYPE_LADDER)
        {
            bool advanced = route.Cursor.FollowConnectedClimb(origin.X, origin.Y, origin.Z);
            // A fall can end on a different ladder after guidance already cleared its peak.
            int lower =
                !advanced
                && (
                    origin.Z < route.LadderPeakZ - 96
                    || route.Inclined[route.Cursor.TargetIndex]
                        && route.Traversal[route.Cursor.TargetIndex].Z - origin.Z > 320
                )
                    ? route.Cursor.LowerClimb(origin.X, origin.Y, origin.Z)
                    : -1;
            if (advanced || lower >= 0 && route.Cursor.RecoverAt(lower))
            {
                route.ResetLadder();
                route.LadderRetryAfter = 0;
                route.LadderPeakZ = origin.Z;
                route.LastIssue = -100;
                route.LastProgress = now;
                Console.WriteLine(
                    $"[ZRNavigation] LADDER TRANSFER bot={bot.PlayerName}; next={route.Cursor.TargetIndex + 1}; fall={lower >= 0}"
                );
            }
        }
    }

    private bool WaitingForRecoveryPoint(AutomaticRoute route, CCSPlayerPawn pawn, Vector origin, float now)
    {
        if (route.RecoveryWaiting)
        {
            int nearby = NearestAllowedRoutePoint(route, origin);
            if (nearby < 0)
            {
                if (now - route.LastIssue >= 1)
                {
                    InvokeMoveTo(pawn.Bot!, origin.X, origin.Y, origin.Z, RouteType.Fastest);
                    route.LastIssue = now;
                }
                return true;
            }
            route.Cursor.RecoverAt(nearby);
            route.RecoveryWaiting = false;
            route.LastIssue = -100;
            route.LastProgress = now;
        }

        return false;
    }

    private void UpdatePursuit(AutomaticRoute route, CCSPlayerPawn pawn, Vector origin, float now)
    {
        var bot = route.Bot;
        var enemy = pawn.Bot!.Enemy.Value;
        bool visible =
            !route.LadderActive
            && bot.TeamNum == 2
            && pawn.Bot.IsEnemyVisible
            && enemy is { IsValid: true, LifeState: 0 }
            && enemy.TeamNum == 3;
        if (visible)
        {
            route.LastVisible = now;
            if (enemy!.AbsOrigin is { } enemyOrigin)
            {
                route.EnemyX = enemyOrigin.X;
                route.EnemyY = enemyOrigin.Y;
                route.EnemyZ = enemyOrigin.Z;
                route.HasEnemyPosition = true;
            }
        }
        var destination = route.Points[route.Cursor.TargetIndex];
        route.NarrowLane = !route.Finished && IsNarrowApproach(route, pawn, origin, destination);
        bool ignoreSight =
            AppDomain.CurrentDomain.GetData("Nvm.ZRTools.CTActor") is nint
            || route.NarrowLane
            || route.Cursor.RouteLocked;
        if (ignoreSight)
        {
            route.LastVisible = -100;
            route.HasEnemyPosition = false;
        }
        bool pursuing = !ignoreSight && visible;
        if (pursuing)
            route.LastProgress = now;
        route.Pursuing = pursuing;
    }

    private void RedirectMissingLanding(
        AutomaticRoute route,
        CCSPlayerPawn pawn,
        Vector origin,
        float now,
        bool jumpInProgress
    )
    {
        var bot = route.Bot;
        bool pursuing = route.Pursuing;
        if (
            !pursuing
            && !route.Finished
            && !jumpInProgress
            && !route.LadderActive
            && route.FailedApproachGoal == null
            && !breakableInputs.ContainsKey(pawn.Handle)
            && pawn.MoveType == MoveType_t.MOVETYPE_WALK
            && (pawn.Flags & 33) == 1
            && pawn.WaterLevel < .4f
            && now >= route.NextLandingProbe
            && (now - route.LastProgress >= .75f || route.Cursor.RecoveryAnchor >= 0)
        )
        {
            route.NextLandingProbe = now + .75f;
            int old = route.Cursor.Stage;
            if (
                route.Cursor.RedirectMissingLanding(
                    i => MissingLanding(pawn, origin, route.Points[i]),
                    i => ClearLandingPath(pawn, origin, route.Points[i])
                )
            )
            {
                pendingTakeoffs.Remove(pawn.Handle);
                recoveryMemory.Remove(pawn.Handle);
                cornerInputs.Remove(pawn.Handle);
                route.BoxRunUp = null;
                route.BoxTakeoff = -1;
                route.CrawlAlignmentGoal = null;
                ClearCrouch(pawn);
                route.LastProgress = route.GroundProgress = now;
                route.LastIssue = -100;
                route.GroundTarget = -1;

                Console.WriteLine(
                    $"[ZRNavigation] MISSING LANDING bot={bot.PlayerName}; old={old + 1}; goal={route.Cursor.TargetIndex + 1}"
                );
            }
        }
    }

    private void AdvanceWaypoint(AutomaticRoute route, CCSPlayerPawn pawn, Vector origin, float now)
    {
        var bot = route.Bot;
        bool pursuing = route.Pursuing;
        bool jumpInProgress = jumpSequences.ContainsKey(pawn.Handle);
        RedirectMissingLanding(route, pawn, origin, now, jumpInProgress);
        var destination = route.Points[route.Cursor.TargetIndex];

        // Ladder progress is measured by height. On foot, reject a nearby
        // waypoint behind a wall even when it fits inside the arrival radius.
        bool Accessible(int index)
        {
            if (route.Traversal[index].Movement == "ladder")
                return true;
            var point = route.Points[index];
            var trace = Trace.TraceEndShape(
                new Vector(origin.X, origin.Y, origin.Z + 36),
                new Vector(point.X, point.Y, point.Z + 36),
                pawn,
                jumpCollision
            );
            var entity = trace.HitEntity();
            return !trace.IsAllSolid
                && (!trace.DidHit() || entity.IsValid && entity.DesignerName == "player");
        }
        bool jumpTakeoff = route.Traversal[route.Cursor.TargetIndex].Movement == "jump";
        bool awaitLanding =
            route.FailedApproachGoal != null
            || jumpInProgress
            || breakableInputs.ContainsKey(pawn.Handle)
            || jumpTakeoff && ((pawn.Flags & 33) != 1 || pawn.MoveType != MoveType_t.MOVETYPE_WALK)
            || LadderExitSteering.AwaitLanding(
                route.Traversal[route.Cursor.TargetIndex].Movement != "ladder",
                route.LadderActive,
                pawn.MoveType == MoveType_t.MOVETYPE_LADDER,
                pawn.MoveType == MoveType_t.MOVETYPE_WALK,
                (pawn.Flags & 1) != 0
            );
        bool narrow = route.NarrowLane || route.Inclined[route.Cursor.TargetIndex];
        if (
            jumpTakeoff
            && (
                !awaitLanding
                || (
                    !jumpInProgress
                    && !route.LadderActive
                    && route.FailedApproachGoal == null
                    && !breakableInputs.ContainsKey(pawn.Handle)
                    && SwimmingSteering.Active(
                        pawn.WaterLevel,
                        OldWaterLevel(pawn),
                        (pawn.Flags & 32) != 0,
                        pawn.MoveType == MoveType_t.MOVETYPE_WALK
                    )
                )
            )
            && !pursuing
            && now - route.LastProgress > 1
            && now >= route.GroundRejoinAfter
        )
        {
            int approach = route.Cursor.LowerTakeoffApproach(origin.X, origin.Y, origin.Z, Accessible);
            if (
                approach < 0
                && !route.LadderActive
                && pawn.WaterLevel < .4f
                && (pawn.Flags & 33) == 1
                && now >= route.NextBoxProbe
            )
            {
                route.NextBoxProbe = now + 1;
                approach = route.Cursor.LowerBoxRunUp(origin.X, origin.Y, origin.Z, i =>
                    ClearLandingPath(pawn, origin, route.Points[i])
                );
            }
            if (approach >= 0 && route.Cursor.RecoverAt(approach))
            {
                route.LastProgress = now;
                route.LastIssue = -100;
                route.GroundRejoinAfter = now + 3;
                recoveryMemory.Remove(pawn.Handle);
                Console.WriteLine(
                    $"[ZRNavigation] TAKEOFF REJOIN bot={bot.PlayerName}; approach={approach + 1}"
                );
            }
        }
        if (
            jumpTakeoff
            && !awaitLanding
            && !route.Finished
            && !pursuing
            && TryClimbToTakeoff(route, origin, destination, now)
        )
            return;

        // Arm a second, raised takeoff on approach. FireTakeoffs still
        // requires a grounded landing and completion of the first jump.
        bool approachingStep =
            jumpInProgress
            && route.Cursor.LastReached >= 0
            && RouteJump.RaisedStep(
                route.Traversal[route.Cursor.LastReached],
                route.Traversal[route.Cursor.TargetIndex]
            );
        if (
            jumpTakeoff
            && (!awaitLanding || approachingStep)
            && !route.Finished
            && !pursuing
            && Math.Pow(destination.X - origin.X, 2) + Math.Pow(destination.Y - origin.Y, 2) <= 128 * 128
            && Math.Abs(destination.Z - origin.Z) <= 60
            && Accessible(route.Cursor.TargetIndex)
        )
        {
            pendingTakeoffs[pawn.Handle] = (route, route.Cursor, route.Cursor.TargetIndex, now, 0);
        }
        else
            pendingTakeoffs.Remove(pawn.Handle);

        // A jump marker is consumed by FireTakeoffs at tick resolution.
        // A bot already standing on the upper step can rejoin there. Check
        // footing and walls without treating overlapping teammates as geometry.
        GraphArrival? arrival =
            awaitLanding ? null
            : jumpTakeoff && !route.Finished
                ? route.Cursor.ObserveStepExit(origin.X, origin.Y, origin.Z, i =>
                    ClearLandingPath(pawn, origin, route.Points[i])
                )
            : route.Cursor.Observe(
                origin.X,
                origin.Y,
                origin.Z,
                narrow ? 36 : Config.WaypointRadius,
                Config.WaypointHeightTolerance,
                narrow ? 36 : Config.WaypointRadius,
                pawn.MoveType == MoveType_t.MOVETYPE_LADDER,
                Accessible,
                !pursuing && (pawn.Flags & 33) == 1 ? route.PositionWatch.Previous : null
            );
        if (arrival is { } reached)
        {
            route.LastProgress = now;
            route.LastIssue = -100;
            if (route.Traversal[reached.Point].Movement == "jump" && !route.Finished)
            {
                var landing = route.Points[route.Cursor.TargetIndex];
                var direction = RouteJump.Direction(landing.X - origin.X, landing.Y - origin.Y);
                if (
                    direction is { } aim
                    && StartJumpPulse(bot, true, aim.X, aim.Y, planned: true, marker: true)
                )
                    Console.WriteLine(
                        $"[ZRNavigation] ROUTE JUMP bot={bot.PlayerName}; takeoff={reached.Point + 1}; next={route.Cursor.TargetIndex + 1}; position={origin}"
                    );
            }
            Console.WriteLine(
                $"[ZRNavigation] AUTO {(reached.Backward ? "REJOIN" : "ARRIVED")} bot={bot.PlayerName}; point={reached.Point + 1}; next={route.Stage + 1}; completed={reached.Completed}"
            );
        }
        // Use the existing 250 ms sample. Do not treat combat, freeze or intentional
        // holds as a failed exit. Navigation must physically revisit the fork.
        if (
            route.Cursor.TrialFork >= 0
            && route.Cursor.CheckTrial(
                now,
                origin.X,
                origin.Y,
                origin.Z,
                pursuing
                    || awaitLanding
                    || route.WaitingAtPoint
                    || (pawn.Flags & 32) != 0
                    || pawn.MoveType == MoveType_t.MOVETYPE_LADDER,
                () => BlockedTrialExit(pawn, origin, destination)
            )
        )
        {
            cornerInputs.Remove(pawn.Handle);
            recoveryMemory.Remove(pawn.Handle);
            route.GroundTarget = -1;
            route.LastIssue = -100;
            route.LastProgress = now;
            route.Hill = null;

            Console.WriteLine(
                $"[ZRNavigation] TRY RETURN bot={bot.PlayerName}; fork={route.Cursor.TrialFork + 1}; via={route.Cursor.TargetIndex + 1}; reason={(route.Cursor.ReturningFromBlockage ? "barrier" : "timeout")}"
            );
        }
    }

    private bool BlockedTrialExit(CCSPlayerPawn pawn, Vector origin, Vector goal)
    {
        if ((pawn.Flags & 1) == 0 || pawn.WaterLevel > .4f || Math.Abs(goal.Z - origin.Z) > 48)
            return false;
        float dx = goal.X - origin.X,
            dy = goal.Y - origin.Y;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        if (distance < 48)
            return false;
        dx /= distance;
        dy /= distance;
        float reach = Math.Min(144, distance);

        // Ignore players and triggers. Reject a step, narrow post or panel
        // that the bot should attack instead of abandoning this branch.
        bool Wall(float side, float height)
        {
            var start = new Vector(origin.X - dy * side, origin.Y + dx * side, origin.Z + height);
            var end = new Vector(start.X + dx * reach, start.Y + dy * reach, start.Z);
            var hit = Trace.TraceEndShape(start, end, pawn, ladderGeometry);
            if (!hit.DidHit() || hit.IsAllSolid || Math.Abs(hit.Normal.Z) > .5f)
                return false;
            var raw = hit.HitEntity();
            if (!raw.IsValid)
                return true;
            var entity = raw.As<CBaseEntity>();
            return !BreakableObstacle.Eligible(entity.DesignerName, entity.Health, entity.TakesDamage);
        }

        return Wall(0, 40) && Wall(0, 80) && Wall(-32, 40) && Wall(32, 40);
    }

    private void IssueRouteGoal(AutomaticRoute route, CCSPlayerPawn pawn, float now, bool resume)
    {
        var bot = route.Bot;
        // One native goal per leg, plus a refresh after native pursuit or a stalled leg.
        bool steering =
            cornerInputs.ContainsKey(pawn.Handle)
            || (crouchInputs.TryGetValue(pawn.Handle, out var crawl) && crawl.Goal != null)
            || breakableInputs.ContainsKey(pawn.Handle)
            || swimmingInputs.ContainsKey(pawn.Handle)
            || jumpSequences.ContainsKey(pawn.Handle)
            || route.LadderActive;
        if (steering)
            return;
        if (route.LastIssue >= 0 && !resume && now - route.LastProgress < Config.WaypointTimeoutSeconds)
            return;
        var goal = route.Points[route.Cursor.TargetIndex];
        InvokeMoveTo(pawn.Bot!, goal.X, goal.Y, goal.Z, RouteType.Fastest);
        route.LastIssue = now;
        route.LastProgress = now;
        Console.WriteLine(
            $"[ZRNavigation] AUTO MOVE bot={bot.PlayerName}; point={route.Stage + 1}; resume={resume}; position={pawn.AbsOrigin}; target={goal}"
        );
    }
}
