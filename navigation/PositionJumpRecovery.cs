using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private void ClearTraversalAfterDrop(AutomaticRoute route, CCSPlayerPawn pawn)
    {
        if (jumpSequences.Remove(pawn.Handle, out var jump))
            ClearJumpSequence(pawn, jump);
        ClearCrouch(pawn);
        cornerInputs.Remove(pawn.Handle);
        RemoveBreakable(pawn);
        RemoveSwimming(pawn);
        attackPointRuns.Remove(pawn.Handle);
        recoveryMemory.Remove(pawn.Handle);
        if (guidedLadders.Remove(pawn.Handle))
            ClearLadderInput(pawn);
        route.LadderActive = route.LadderAttached = route.LadderExiting = route.LadderExitJumped = false;
        route.LadderRetryAfter = 0;
        route.RecoveryWaiting = false;
        route.CrawlAlignmentGoal = null;
        route.DropColumn = null;
        route.FailedApproachGoal = null;
        route.WaitingAtPoint = false;
        route.WaitNode = -1;
        route.SlowWalking = false;
        route.Pursuing = false;
        route.HasEnemyPosition = false;
        route.LastVisible = -100;
        route.FallWatch.Reset();
        route.Passage = null;
        route.Hill = null;
        route.BoxRunUp = null;
        route.BoxTakeoff = -1;
        pendingTakeoffs.Remove(pawn.Handle);
    }

    private bool TryRecoverFall(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        var o = pawn.AbsOrigin!;
        int old = route.Cursor.TargetIndex;
        bool grounded =
            pawn.MoveType == MoveType_t.MOVETYPE_WALK && (pawn.Flags & 33) == 1 && pawn.WaterLevel < .4f;
        bool fell = route.FallWatch.Observe(now, o.Z, grounded, route.Points[old].Z - o.Z);
        if (
            route.WaitingAtPoint
            || route.Pursuing
            || route.DropColumn != null
            || jumpSequences.ContainsKey(pawn.Handle)
            || breakableInputs.ContainsKey(pawn.Handle)
            || attackPointRuns.ContainsKey(pawn.Handle)
        )
            return false;
        int adjacent = -1;
        if (grounded && !route.LadderActive && now - route.LastProgress >= 2 && now >= route.NextSegmentProbe)
        {
            route.NextSegmentProbe = now + 1;
            adjacent = TraversalRecovery.AdjacentStart(route.Graph, route.Cursor, o.X, o.Y, o.Z);
        }
        bool stranded =
            grounded
            && !fell
            && !route.LadderActive
            && !route.LadderExiting
            && now - route.LastProgress >= 6
            && route.Points[old].Z - o.Z >= 192
            && now >= route.NextLowerApproach;
        if (stranded)
            route.NextLowerApproach = now + 1.5f;
        if (!fell && adjacent < 0 && !stranded)
            return false;
        foreach (
            int entry in adjacent >= 0 ? new[] { adjacent }
            : stranded ? TraversalRecovery.LowerApproaches(route.Graph, route.Cursor, o.X, o.Y, o.Z)
            : TraversalRecovery.FallEntrances(route.Graph, route.Cursor, o.X, o.Y, o.Z)
        )
        {
            if (!ClearLandingPath(pawn, o, route.Points[entry]))
                continue;
            ClearTraversalAfterDrop(route, pawn);
            route.Cursor = new GraphCursor(route.Graph, entry);
            route.GroundTarget = -1;
            route.LastIssue = -100;
            route.LastProgress = now;
            route.GroundRejoinAfter = now + 2;

            Console.WriteLine(
                $"[ZRNavigation] FALL ENTRANCE bot={route.Bot.PlayerName}; adjacent={adjacent >= 0}; old={old + 1}; next={entry + 1}; position={o}; traversal_success=False"
            );
            return true;
        }
        return false;
    }

    private bool UpdatePositionJump(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        var o = pawn.AbsOrigin!;
        if (route.PositionWatch.Observe(now, o.X, o.Y, o.Z))
        {
            ClearTraversalAfterDrop(route, pawn);
            route.JumpReanchorGraph = ReadAutomaticPoints() ?? route.Graph;
            route.JumpReanchorPending = true;
            Console.WriteLine(
                $"[ZRNavigation] POSITION JUMP bot={route.Bot.PlayerName}; old_target={route.Cursor.TargetIndex + 1}; position={o}; traversal_success=False"
            );
        }
        if (!route.JumpReanchorPending)
            return false;
        var graph = route.JumpReanchorGraph ?? route.Graph;
        int nearest = TraversalRecovery.NearbyAfterJump(graph, o.X, o.Y, o.Z);
        if (nearest < 0)
            return true; // Wait for a nearby supported route height instead of resuming a distant stale target.
        if (route.Graph != graph)
            route.Inclined = RouteTerrain.InclinedClimbs(graph);
        route.Graph = graph;
        route.Points = graph
            .Points.Select(p => new CounterStrikeSharp.API.Modules.Utils.Vector(p.X, p.Y, p.Z))
            .ToArray();
        route.Retarget(nearest, now);
        route.JumpReanchorPending = false;
        route.JumpReanchorGraph = null;
        route.GroundTarget = -1;
        route.GroundRejoinAfter = now + 2;
        Console.WriteLine(
            $"[ZRNavigation] POSITION REANCHOR bot={route.Bot.PlayerName}; point={nearest + 1}; position={o}; reason=external-position-jump; traversal_success=False"
        );
        return false;
    }
}
