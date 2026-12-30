using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private readonly StackWindows stackWindows = new();

    // A platform can start beneath a pressure pad. Only use the pad when
    // tracing down to the actual anchor finds walkable world geometry first.
    private bool BoardingPad(CCSPlayerPawn pawn, ref GraphPoint goal)
    {
        if (
            goal.Ride == null
            || pawn.AbsOrigin is not { } o
            || goal.Z >= o.Z
            || Math.Pow(goal.X - o.X, 2) + Math.Pow(goal.Y - o.Y, 2) > 192 * 192
        )
            return false;
        var hit = Trace.TraceEndShape(
            new Vector(goal.X, goal.Y, o.Z + 18),
            new Vector(goal.X, goal.Y, goal.Z),
            pawn,
            ladderGeometry
        );
        if (
            !hit.DidHit()
            || hit.IsAllSolid
            || hit.Normal.Z < .7f
            || hit.HitEntity() is not { IsValid: true, DesignerName: "worldent" or "worldspawn" }
        )
            return false;
        goal = goal with { Z = hit.EndPos.Z };
        return true;
    }

    private bool WaitExitClear(
        CCSPlayerPawn pawn,
        GraphPoint board,
        GraphPoint? projected = null,
        bool pad = false,
        bool crossingGap = false
    )
    {
        var o = pawn.AbsOrigin!;
        var next = projected ?? board;
        bool nearby = RouteWait.ExitNearby(next, o.X, o.Y, o.Z);
        if (!nearby && !crossingGap)
            return false;
        // Check a standing corridor and supported floor; line-of-sight alone must not send bots into a shaft.
        // A step-up trace starts at knee height. The top still belongs
        // at standing height, not another step above the bot's head.
        float feet = Math.Max(o.Z, next.Z);
        var trace = Trace.TraceHullShape(
            new Vector(o.X, o.Y, feet + 18.25f),
            new Vector(next.X, next.Y, feet + 18.25f),
            new Vector(-15.9f, -15.9f, 0),
            new Vector(15.9f, 15.9f, 53.75f),
            pawn,
            ladderGeometry
        );
        bool corridorClear = !trace.DidHit() && !trace.IsAllSolid;
        if (!corridorClear)
            return false;
        bool supported = true;
        float previous = o.Z;
        // An anchored deck at its berth may have a gap before its edge.
        // Check the landing at either end. Ordinary walks need every step.
        if (crossingGap)
            previous = next.Z;
        for (int step = crossingGap ? 4 : 1; step <= 4; step++)
        {
            float t = step / 4f,
                x = o.X + (next.X - o.X) * t,
                y = o.Y + (next.Y - o.Y) * t,
                z = o.Z + (next.Z - o.Z) * t;
            var floor = Trace.TraceHullShape(
                new Vector(x, y, z + 20),
                new Vector(x, y, z - 24),
                new Vector(-8, -8, 0),
                new Vector(8, 8, 2),
                pawn,
                ladderGeometry
            );
            if (
                !floor.DidHit()
                || floor.IsAllSolid
                || floor.Normal.Z < .5f
                || Math.Abs(floor.EndPos.Z - previous) > 20
            )
            {
                supported = false;
                break;
            }
            if (crossingGap && next.Movement == "walk")
            {
                var landing = floor.HitEntity();
                return landing.IsValid
                    && landing.EntityHandle.Raw != pawn.GroundEntity.Raw
                    && landing.DesignerName != "player";
            }
            // An empty shaft can have a second floor at boarding height.
            // WAIT -> RIDE releases only onto the ride's own top surface.
            if (step == 4 && next.Movement == "ride")
            {
                var support = floor.HitEntity();
                if (!support.IsValid)
                    return false;
                if (decks.GetValueOrDefault(board) is { } anchor)
                {
                    if (pad && support.DesignerName is "worldent" or "worldspawn")
                        return true;
                    if (anchor.Ground != support.EntityHandle.Raw)
                        return false;
                }
                else if (board.Ride != null || !RouteWait.Platform(support.DesignerName))
                    return false;
                else
                    BindDeck(board, support.As<CBaseEntity>());
            }
            previous = floor.EndPos.Z;
        }
        return RouteWait.Release(nearby || crossingGap, corridorClear, supported);
    }

    private uint RideSupport(CCSPlayerPawn pawn, GraphPoint? board = null)
    {
        var ground = pawn.GroundEntity.Value;
        return
            (pawn.Flags & 1) != 0
            && ground is { IsValid: true }
            && (
                RouteWait.Platform(ground.DesignerName)
                || (board is { } p && decks.GetValueOrDefault(p)?.Ground == pawn.GroundEntity.Raw)
            )
            ? pawn.GroundEntity.Raw
            : 0;
    }

    // A long ride just below a walk marker can leave an empty gap.
    // Only wait on the dock, without completing the RIDE or moving the cursor.
    private bool HoldOnDock(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        route.DockHeldUntil = 0;
        int i = route.Cursor.TargetIndex,
            prior = route.Cursor.LastReached;
        if (
            route.Finished
            || route.WaitingAtPoint
            || prior < 0
            || route.Traversal[i].Movement != "ride"
            || route.Graph.Next[i] is not [var exit]
            || route.Pursuing
            || pawn.Bot?.IsEnemyVisible == true
            || (pawn.Flags & 33) != 1
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || pawn.AbsOrigin is not { } o
            || jumpSequences.ContainsKey(pawn.Handle)
            || RideSupport(pawn) != 0
            || !RouteWait.AtDock(
                route.Traversal[prior],
                route.Traversal[i],
                route.Traversal[exit],
                o.X,
                o.Y,
                o.Z
            )
        )
        {
            route.DockNode = -1;
            return false;
        }
        var p = route.Points[i];
        var deck = Trace.TraceHullShape(
            new Vector(p.X, p.Y, p.Z + 20),
            new Vector(p.X, p.Y, p.Z - 20),
            new Vector(-10, -10, 0),
            new Vector(10, 10, 2),
            pawn,
            ladderGeometry
        );
        if (deck.DidHit() && !deck.IsAllSolid && deck.Normal.Z > .6f)
        {
            var body = Trace.TraceHullShape(
                new Vector(o.X, o.Y, o.Z + 3),
                new Vector(p.X, p.Y, o.Z + 3),
                new Vector(-16, -16, 0),
                new Vector(16, 16, 70),
                pawn,
                ladderGeometry
            );
            if (!body.DidHit() && !body.IsAllSolid)
            {
                cornerInputs[pawn.Handle] = new(route.Bot, p, now);
                return true;
            }
            return false;
        }
        if (route.DockNode != i)
        {
            route.DockStarted = now;
            route.DockNode = i;
            Console.WriteLine($"[ZRNavigation] DOCK WAIT bot={route.Bot.PlayerName}; point={i + 1}");
        }
        if (now - route.DockStarted >= 32)
            return false;
        route.DockHeldUntil = now + .4f;
        route.LastProgress = now;
        route.LastIssue = -100;
        cornerInputs.Remove(pawn.Handle);
        recoveryMemory.Remove(pawn.Handle);
        HoldWaitInput(pawn);
        return true;
    }

    private bool UpdateWaitPoint(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        var o = pawn.AbsOrigin!;
        bool returning = false,
            pad = false;
        int sampled = route.Cursor.TargetIndex;
        GraphPoint? projected = null;
        if (
            !route.Finished
            && route.Traversal[route.Cursor.TargetIndex] is { Movement: "ride", Ride: not null } marker
        )
        {
            var destination = DeckGoal(marker, pawn);
            int index = route.Cursor.TargetIndex;
            var prior = route.Points[index];
            if (route.WaitingAtPoint && route.Graph.Next[index] is [var exit])
                returning = RouteWait.Returning(
                    destination,
                    route.Traversal[exit],
                    destination.X - prior.X,
                    destination.Y - prior.Y,
                    destination.Z - prior.Z
                );
            pad = decks.GetValueOrDefault(marker) != null && BoardingPad(pawn, ref destination);
            if (pad)
            {
                // Step onto a solid pressure pad and stay there until the platform picks us up.
                if (
                    !route.WaitingAtPoint
                    && RouteWait.Arrived(destination, o.X, o.Y, o.Z, (pawn.Flags & 1) != 0)
                )
                {
                    cornerInputs.Remove(pawn.Handle);
                    route.LastProgress = route.GroundProgress = now;
                    route.DockHeldUntil = now + .4f;
                    HoldWaitInput(pawn);
                    return true;
                }
                returning = false;
            }
            projected = destination;
            route.Points[index] = new Vector(destination.X, destination.Y, destination.Z);
        }
        if (
            HoldOnDock(route, pawn, now)
            || WaitForLanding(route, pawn, now)
            || GuideMovingDeck(route, pawn, now)
        )
            return true;
        // The mover itself can carry a WAIT passenger past the boarding marker.
        // Use the ordinary RIDE hold and exit probes once that happens.
        bool carried =
            route.WaitingAtPoint
            && projected != null
            && route.Traversal[route.WaitNode].Movement == "wait"
            && route.Graph.Next[sampled] is [var landing]
            && decks.GetValueOrDefault(route.Traversal[sampled]) is { } deck
            && RouteWait.CarriedFromDock(
                route.Traversal[sampled],
                route.Traversal[landing],
                o.X,
                o.Y,
                deck.Ground,
                pawn.GroundEntity.Raw
            );
        if (!route.WaitingAtPoint || carried)
        {
            if (
                route.Finished
                || route.Traversal[route.Cursor.TargetIndex].Movement is not ("wait" or "stack" or "ride")
            )
                return false;
            int node = route.Cursor.TargetIndex;
            if (
                pawn.MoveType != MoveType_t.MOVETYPE_WALK
                || !carried
                    && !RouteWait.Arrived(
                        projected ?? DeckGoal(route.Traversal[node], pawn),
                        o.X,
                        o.Y,
                        o.Z,
                        (pawn.Flags & 1) != 0
                    )
            )
                return false;
            var point = route.Traversal[node];
            if (point.Movement == "ride")
            {
                if (route.Graph.Next[node].Length == 0)
                    return false;
                route.RideGround = RideSupport(pawn, point);
                if (route.RideGround == 0)
                    return false;
                route.RideStarted = now;
            }
            route.StackUntil = point.Movement == "stack" ? stackWindows.Join(point, node, now) : 0;
            route.Cursor.CompleteWaitPoint();
            route.WaitNode = node;
            route.WaitingAtPoint = true;
            route.WaitProbeAt = -100;
            ClearCrouch(pawn);
            cornerInputs.Remove(pawn.Handle);
            RemoveBreakable(pawn);
            RemoveSwimming(pawn);
            attackPointRuns.Remove(pawn.Handle);
            recoveryMemory.Remove(pawn.Handle);
            if (jumpSequences.Remove(pawn.Handle, out var jump))
                ClearJumpSequence(pawn, jump);
            if (guidedLadders.Remove(pawn.Handle))
                ClearLadderInput(pawn);
            route.LadderActive = route.LadderExiting = route.LadderAttached = false;
            Console.WriteLine(
                $"[ZRNavigation] WAIT BEGIN bot={route.Bot.PlayerName}; point={node + 1}; next={(route.Finished ? 0 : route.Cursor.TargetIndex + 1)}"
            );
        }
        route.Pursuing = false;
        route.HasEnemyPosition = false;
        route.LastVisible = -100;
        route.SlowWalking = false;
        route.LastProgress = route.GroundProgress = now;
        if (route.StackUntil > 0 && now >= route.StackUntil)
        {
            // Give the pack a short grounded start. Explicit jumps and ladder guidance still win.
            route.StackReleasedUntil = now + .65f;
            route.StackUntil = 0;
            route.WaitingAtPoint = false;
            route.WaitNode = -1;
            route.LastIssue = -100;
            recoveryMemory.Remove(pawn.Handle);
            return false;
        }
        if (now - route.WaitProbeAt >= .5f)
        {
            route.WaitProbeAt = now;
            if (
                route.Traversal[route.WaitNode].Movement == "ride"
                && (
                    RideSupport(pawn, route.Traversal[route.WaitNode]) != route.RideGround
                    || now - route.RideStarted >= 60
                )
            )
            {
                // Lost the platform or missed an exit. Never hold a fallen bot in midair.
                route.WaitingAtPoint = false;
                route.WaitNode = -1;
                route.LastIssue = -100;
                recoveryMemory.Remove(pawn.Handle);
                return false;
            }
            int index = route.Cursor.TargetIndex;
            var board = route.Traversal[index];
            bool boarding =
                projected is { } at
                && !pad
                && route.Graph.Next[index] is [var exit]
                && RouteWait.AtBerth(board, at, route.Traversal[exit], o.X, o.Y, o.Z);
            bool disembark = RouteWait.AtLanding(route.Traversal[route.WaitNode], board, o.X, o.Y, o.Z);
            if (
                route.StackUntil == 0
                && !route.Finished
                && (pawn.Flags & 1) != 0
                && !returning
                && RouteWait.ReadyToProbe(route.Traversal[sampled], board)
                && WaitExitClear(pawn, board, projected, pad, boarding || disembark)
            )
            {
                if ((boarding || disembark) && route.Points[index].Z > o.Z + 18)
                {
                    var aim = route.Points[index];
                    if (
                        RouteJump.Direction(aim.X - o.X, aim.Y - o.Y) is not { } direction
                        || !StartJumpPulse(
                            route.Bot,
                            true,
                            direction.X,
                            direction.Y,
                            planned: true,
                            marker: true,
                            runUp: .12f
                        )
                    )
                        return true;
                    // Correct inherited sideways speed toward the fixed shore.
                    // The boarding target moves with the vehicle.
                    if (disembark && jumpSequences.TryGetValue(pawn.Handle, out var jump))
                    {
                        jump.BoxLanding = board;
                        jump.MoveUntil = jump.JumpAt + ShortJumpHold;
                    }
                }
                route.WaitingAtPoint = false;
                route.WaitNode = -1;
                route.LastIssue = -100;
                recoveryMemory.Remove(pawn.Handle);
                if (board.Ride != null || disembark)
                {
                    cornerInputs[pawn.Handle] = new(
                        route.Bot,
                        route.Points[route.Cursor.TargetIndex],
                        now,
                        12,
                        true
                    );
                    return true;
                }
                Console.WriteLine(
                    $"[ZRNavigation] WAIT END bot={route.Bot.PlayerName}; next={route.Cursor.TargetIndex + 1}; exit_supported=True"
                );
                return false;
            }
            // The current origin moves with an elevator. Do not steer back to the saved boarding coordinates.
            InvokeMoveTo(pawn.Bot!, o.X, o.Y, o.Z, RouteType.Fastest);
        }
        HoldWaitInput(pawn);
        return true;
    }

    private static void HoldWaitInput(CCSPlayerPawn pawn)
    {
        if (pawn.Bot is not { } bot || pawn.MovementServices is not { } move)
            return;
        const ulong mask = 8 | 16 | 512 | 1024 | 2 | 1 | 32 | 2048;
        bot.ForwardSpeed = bot.LeftSpeed = 0;
        move.CmdForwardMove = move.CmdLeftMove = 0;
        bot.ButtonFlags &= ~mask;
        move.QueuedButtonDownMask &= ~mask;
        move.QueuedButtonChangeMask |= mask;
    }

    private void ApplyWaitInput()
    {
        float now = Server.CurrentTime;
        foreach (var route in automaticRoutes.Values)
        {
            if (!route.WaitingAtPoint && now >= route.DockHeldUntil && now >= route.StackReleasedUntil)
                continue;
            if (!route.Bot.IsValid || route.Bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn)
                continue;
            if (route.WaitingAtPoint || now < route.DockHeldUntil)
            {
                HoldWaitInput(pawn);
                continue;
            }
            if (
                route.LadderActive
                || jumpSequences.ContainsKey(pawn.Handle)
                || (pawn.Flags & 1) == 0
                || pawn.Bot is not { } bot
                || pawn.MovementServices is not { } move
            )
                continue;
            bot.ButtonFlags &= ~2UL;
            move.QueuedButtonDownMask &= ~2UL;
            move.QueuedButtonChangeMask |= 2UL;
        }
    }
}
