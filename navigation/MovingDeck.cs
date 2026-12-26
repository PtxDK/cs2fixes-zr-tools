using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    // Capture the board-relative position once per round. Keep a serialised
    // entity handle, never a native pointer to a platform that may break.
    private readonly Dictionary<GraphPoint, DeckAnchor?> decks = new();

    private sealed record DeckAnchor(uint Ground, RideAnchor Local);

    private void LocateDecks(RouteGraph graph, CCSPlayerPawn pawn)
    {
        foreach (var point in graph.Points)
        {
            if (point.Movement != "ride" || !decks.TryAdd(point, null))
                continue;
            if (point.Ride is { } saved)
            {
                if (MovingPlatform.Find(saved) is { } platform)
                {
                    decks[point] = new(platform.EntityHandle.Raw, saved);
                    Console.WriteLine(
                        $"[ZRNavigation] RIDE BOUND support={saved.EntityClass}; name={saved.EntityName}"
                    );
                }
                continue;
            }
            var hit = Trace.TraceHullShape(
                new Vector(point.X, point.Y, point.Z + 12),
                new Vector(point.X, point.Y, point.Z - 24),
                new Vector(-4, -4, 0),
                new Vector(4, 4, 2),
                pawn,
                ladderGeometry
            );
            if (
                !hit.DidHit()
                || hit.IsAllSolid
                || hit.HitEntity() is not { IsValid: true } entity
                || entity.DesignerName is "worldspawn" or "player"
            )
                continue;
            if (entity.DesignerName != "worldent")
                BindDeck(point, entity.As<CBaseEntity>());
        }
    }

    private void BindDeck(GraphPoint point, CBaseEntity deck)
    {
        if (deck.AbsOrigin is not { } o || deck.AbsRotation is not { } angles)
            return;
        var (x, y) = RideAnchor.Rotate(point.X - o.X, point.Y - o.Y, -angles.Y);
        var local = new RideAnchor(deck.DesignerName, "", x, y, point.Z - o.Z);
        decks[point] = new(deck.EntityHandle.Raw, local);
        Console.WriteLine(
            $"[ZRNavigation] RIDE ANCHOR support={deck.DesignerName}; offset={local.X:F0},{local.Y:F0},{local.Z:F0}"
        );
    }

    private GraphPoint DeckGoal(GraphPoint point, CCSPlayerPawn pawn)
    {
        if (
            decks.GetValueOrDefault(point) is not { } anchor
            || point.Ride == null && pawn.GroundEntity.Raw != anchor.Ground
            || MovingPlatform.Position(anchor.Ground, anchor.Local) is not { } at
        )
            return point;
        return point with { X = at.X, Y = at.Y, Z = at.Z };
    }

    // A takeoff leading to a ride may outlive its original landing.
    // Probe the usual landing and, if the runway still exists, a later one.
    private bool WaitForLanding(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        int i = route.Cursor.TargetIndex;
        if (
            route.Finished
            || route.WaitingAtPoint
            || route.Pursuing
            || route.Cursor.Returning
            || route.Traversal[i].Movement != "jump"
            || route.Graph.Next[i] is not [var landing]
            || (pawn.Flags & 33) != 1
            || pawn.AbsOrigin is not { } o
            || !RouteJump.AtTakeoff(
                route.Points[i].X - o.X,
                route.Points[i].Y - o.Y,
                route.Points[i].Z - o.Z,
                176
            )
            || RouteWait.DescendingRide(route.Graph, landing) < 0
        )
            return false;
        var start = route.Points[i];
        var end = route.Points[landing];
        if (RouteJump.Direction(end.X - start.X, end.Y - start.Y) is not { } aim)
            return false;

        bool Supported(float distance)
        {
            float x = start.X + distance * aim.X,
                y = start.Y + distance * aim.Y;
            var hit = Trace.TraceHullShape(
                new Vector(x, y, start.Z + 20),
                new Vector(x, y, start.Z - (distance < 160 ? 20 : 136)),
                new Vector(-6, -6, 0),
                new Vector(6, 6, 2),
                pawn,
                ladderGeometry
            );
            return hit.DidHit()
                && !hit.IsAllSolid
                && hit.Normal.Z > .6f
                && !(hit.HitEntity() is { IsValid: true, DesignerName: "player" });
        }
        // Prefer a supported run-up over landing on the first piece of
        // debris in a gap. A missing runway means we need the nearer deck.
        float runway = Supported(56) && Supported(112) && Supported(112 + 196) ? 112 : 0;
        if (runway > 0 || Supported(196))
        {
            // Own the run-up from release to takeoff. Otherwise native navigation
            // can jump from the waiting position, a full stride before the lip.
            recoveryMemory.Remove(pawn.Handle);
            pendingTakeoffs[pawn.Handle] = (route, route.Cursor, i, now, runway);
            cornerInputs[pawn.Handle] = new(route.Bot, start, now, 0, true);
            route.LastProgress = now;
            return true;
        }

        pendingTakeoffs.Remove(pawn.Handle);
        cornerInputs.Remove(pawn.Handle);
        recoveryMemory.Remove(pawn.Handle);
        route.DockHeldUntil = now + .4f;
        route.LastProgress = route.GroundProgress = now;
        route.LastIssue = -100;
        HoldWaitInput(pawn);
        return true;
    }

    // The recorded exit can itself be a collapsing step. Look for actual
    // support along the outbound walk before committing to a short jump.
    private bool ExitDeck(AutomaticRoute route, CCSPlayerPawn pawn, int ride, float now)
    {
        int exitIndex = route.Graph.Next[ride][0];
        var exit = route.Traversal[exitIndex];
        var o = pawn.AbsOrigin!;
        if (Math.Abs(exit.Z - o.Z) > 72 || Math.Pow(exit.X - o.X, 2) + Math.Pow(exit.Y - o.Y, 2) > 148 * 148)
            return false;
        bool walk = WaitExitClear(pawn, exit);
        if (!walk)
        {
            if (route.Graph.Next[exitIndex] is not [var beyond] || route.Traversal[beyond].Movement != "walk")
                return false;
            var next = route.Points[beyond];
            if (RouteJump.Direction(next.X - exit.X, next.Y - exit.Y) is not { } direction)
                return false;
            float x = exit.X + direction.X * 112,
                y = exit.Y + direction.Y * 112;
            var floor = Trace.TraceHullShape(
                new Vector(x, y, exit.Z + 18),
                new Vector(x, y, exit.Z - 96),
                new Vector(-8, -8, 0),
                new Vector(8, 8, 2),
                pawn,
                ladderGeometry
            );
            if (
                !floor.DidHit()
                || floor.IsAllSolid
                || floor.Normal.Z < .6f
                || floor.HitEntity() is { IsValid: true } entity
                    && (entity.Handle == pawn.GroundEntity.Value?.Handle || entity.DesignerName == "player")
            )
                return false;
            if (
                RouteJump.Direction(x - o.X, y - o.Y) is not { } aim
                || !StartJumpPulse(route.Bot, true, aim.X, aim.Y, planned: true, marker: true, runUp: .34f)
            )
                return false;
        }
        cornerInputs.Remove(pawn.Handle);
        route.Cursor.LeaveDeck(ride, jumpingPastExit: !walk);
        ClearCrouch(pawn);
        route.LastIssue = -100;
        route.LastProgress = now;
        Console.WriteLine($"[ZRNavigation] DECK EXIT point={ride + 1}; walk={walk}; position={o}");
        return true;
    }

    // A descending platform carries the landing markers away from their
    // recorded positions. Follow the actual floor toward the disembarkation
    // side and stop short of the gap, even if the deck reverses direction.
    private bool GuideMovingDeck(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        if (
            route.Finished
            || route.WaitingAtPoint
            || route.Cursor.Returning
            || (pawn.Flags & 1) == 0
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || pawn.GroundEntity.Value is not { IsValid: true } deck
            || deck.DesignerName is "worldspawn" or "player"
        )
            return false;

        int ride = RouteWait.DescendingRide(route.Graph, route.Cursor.TargetIndex);
        if (
            ride < 0
            || (
                decks.GetValueOrDefault(route.Traversal[ride]) is { } known
                    ? known.Ground != pawn.GroundEntity.Raw
                    : deck.DesignerName != "func_tracktrain"
            )
        )
            return false;

        var o = pawn.AbsOrigin!;
        if (ExitDeck(route, pawn, ride, now))
            return true;
        var goal = DeckGoal(route.Traversal[ride], pawn);
        var direction = RouteJump.Direction(goal.X - o.X, goal.Y - o.Y) ?? (X: 0f, Y: 0f);

        if (jumpSequences.Remove(pawn.Handle, out var jump))
            ClearJumpSequence(pawn, jump);
        recoveryMemory.Remove(pawn.Handle);
        route.LastProgress = route.GroundProgress = now;
        const float ahead = 100;
        var x = o.X + direction.X * ahead;
        var y = o.Y + direction.Y * ahead;
        var floor = Trace.TraceHullShape(
            new Vector(x, y, o.Z + 16),
            new Vector(x, y, o.Z - 72),
            new Vector(-4, -4, 0),
            new Vector(4, 4, 2),
            pawn,
            ladderGeometry
        );
        crouchInputs[pawn.Handle] = new(route.Bot, null, now);
        if (
            (direction.X != 0 || direction.Y != 0)
            && floor.DidHit()
            && !floor.IsAllSolid
            && floor.Normal.Z > .6f
            && floor.HitEntity() is { IsValid: true } entity
            && entity.Handle == deck.Handle
        )
        {
            cornerInputs[pawn.Handle] = new(route.Bot, new Vector(x, y, o.Z), now, 12, true);
        }
        else
        {
            cornerInputs.Remove(pawn.Handle);
            route.DockHeldUntil = now + .4f;
            HoldWaitInput(pawn);
        }
        return true;
    }
}
