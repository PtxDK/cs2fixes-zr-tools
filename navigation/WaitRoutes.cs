using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private readonly StackWindows stackWindows = new();

    private bool WaitExitClear(CCSPlayerPawn pawn, GraphPoint next)
    {
        var o = pawn.AbsOrigin!;
        bool nearby = RouteWait.ExitNearby(next, o.X, o.Y, o.Z);
        if (!nearby)
            return false;
        // Check a standing corridor and supported floor; line-of-sight alone must not send bots into a shaft.
        var trace = Trace.TraceHullShape(
            new Vector(o.X, o.Y, o.Z + 18),
            new Vector(next.X, next.Y, next.Z + 18),
            new Vector(-16, -16, 0),
            new Vector(16, 16, 72),
            pawn,
            ladderGeometry
        );
        if (trace.DidHit() || trace.IsAllSolid)
            return false;
        float previous = o.Z;
        bool supported = true;
        for (int step = 1; step <= 4; step++)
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
            previous = floor.EndPos.Z;
        }
        return RouteWait.Release(nearby, !trace.DidHit() && !trace.IsAllSolid, supported);
    }

    private static uint RideSupport(CCSPlayerPawn pawn)
    {
        var ground = pawn.GroundEntity.Value;
        return (pawn.Flags & 1) != 0 && ground is { IsValid: true } && RouteWait.Platform(ground.DesignerName)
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
        if (HoldOnDock(route, pawn, now))
            return true;
        if (!route.WaitingAtPoint)
        {
            if (
                route.Finished
                || route.Traversal[route.Cursor.TargetIndex].Movement is not ("wait" or "stack" or "ride")
            )
                return false;
            int node = route.Cursor.TargetIndex;
            if (
                pawn.MoveType != MoveType_t.MOVETYPE_WALK
                || !RouteWait.Arrived(route.Traversal[node], o.X, o.Y, o.Z, (pawn.Flags & 1) != 0)
            )
                return false;
            var point = route.Traversal[node];
            if (point.Movement == "ride")
            {
                if (route.Graph.Next[node].Length == 0)
                    return false;
                route.RideGround = RideSupport(pawn);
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
                && (RideSupport(pawn) != route.RideGround || now - route.RideStarted >= 60)
            )
            {
                // Lost the platform or missed an exit. Never hold a fallen bot in midair.
                route.WaitingAtPoint = false;
                route.WaitNode = -1;
                route.LastIssue = -100;
                recoveryMemory.Remove(pawn.Handle);
                return false;
            }
            if (
                route.StackUntil == 0
                && !route.Finished
                && (pawn.Flags & 1) != 0
                && WaitExitClear(pawn, route.Traversal[route.Cursor.TargetIndex])
            )
            {
                route.WaitingAtPoint = false;
                route.WaitNode = -1;
                route.LastIssue = -100;
                recoveryMemory.Remove(pawn.Handle);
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
