using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private sealed class AttackRun
    {
        public required AutomaticRoute Route;
        public required int Node;
        public required int Next;
        public required Vector Slot;
        public float YieldUntil,
            RetryYield;
        public string LastTrace = "not sampled";
        public CBaseEntity? KnownTarget;
        public int SlotNumber = -1;
        public required int QueueCenter;
        public AttackTarget? Contact;
        public float LastGoal = -100,
            LastSlot = -100;
        public AttackCycle Cycle = new();
        public bool DoorUseSent,
            WaitingGate;
        public string DoorState = "none";
    }

    private readonly Dictionary<nint, AttackRun> attackPointRuns = new();

    private AttackRun BeginAttackPoint(AutomaticRoute route, int node)
    {
        route.Cursor.CompleteAttackPoint();
        return new()
        {
            Route = route,
            Node = node,
            Next = route.Finished ? -1 : route.Cursor.TargetIndex,
            Slot = route.Points[node],
            QueueCenter = RouteAttack.RowCenter(route.Graph, node),
        };
    }

    // Probe only the reserved player's width. Once a board breaks, the
    // middle of the marker may be empty while a lower plank still blocks it.
    private AttackTarget? LaneContact(CCSPlayerPawn pawn, GraphPoint point, Vector at)
    {
        var target = point.Attack!;
        float dx = target.X - point.X,
            dy = target.Y - point.Y;
        float len = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
        dx /= len;
        dy /= len;
        var eye = new Vector(at.X, at.Y, at.Z + 62);
        foreach (var (side, height) in AttackSpacing.BoardSamples)
        {
            var end = new Vector(at.X + dx * 50 - dy * side, at.Y + dy * 50 + dx * side, at.Z + height);
            var ray = Trace.TraceEndShape(eye, end, pawn, ladderGeometry);
            var raw = ray.HitEntity();
            if (!raw.IsValid || raw.DesignerName != target.EntityClass)
                continue;
            var hit = raw.As<CBaseEntity>();
            if (
                !hit.TakesDamage
                || hit.Health <= 0
                || !string.IsNullOrEmpty(target.EntityName) && hit.Entity?.Name != target.EntityName
            )
                continue;
            return target with { X = ray.EndPos.X, Y = ray.EndPos.Y, Z = ray.EndPos.Z };
        }
        return null;
    }

    private bool FrontBotWaiting(AttackRun run, Vector origin, Vector at)
    {
        float DistanceSquared(Vector p)
        {
            float x = p.X - at.X,
                y = p.Y - at.Y,
                z = p.Z - at.Z;
            return x * x + y * y + z * z;
        }

        float distance = DistanceSquared(origin);
        foreach (var other in attackPointRuns.Values)
        {
            if (other == run || other.SlotNumber >= 0 || other.QueueCenter != run.QueueCenter)
                continue;
            if (
                other.Route.Bot.IsValid
                && other.Route.Bot.PlayerPawn.Value is { IsValid: true, LifeState: 0, AbsOrigin: { } feet }
                && AttackSpacing.YieldSlot(distance, DistanceSquared(feet))
            )
                return true;
        }
        return false;
    }

    private bool TryAttackSlot(AttackRun run, CCSPlayerPawn pawn, Vector origin, float now)
    {
        if (run.SlotNumber >= 0)
            return true;
        if (now - run.LastSlot < .5f)
            return run.SlotNumber >= 0;
        run.LastSlot = now;
        foreach (var (node, slot) in RouteAttack.FrontRow(run.Route.Graph, run.Node))
        {
            var point = run.Route.Traversal[node];
            var target = point.Attack!;
            var xy =
                target.EntityClass == "func_breakable" && run.Route.Graph.AttackGroups[node].Length > 1
                    ? RouteAttack.PanelSlot(point, slot)
                    : RouteAttack.Slot(target.X, target.Y, point.X, point.Y, slot);
            var at = new Vector(xy.X, xy.Y, point.Z);
            if (
                slot != 0
                && run.Route.Graph.AttackGroups[node]
                    .Any(i =>
                        i != node
                        && run.Route.Traversal[i].Attack is { } adjacent
                        && Math.Abs(adjacent.Z - target.Z) < 48
                        && !AttackSpacing.OwnSide(at.X, at.Y, target.X, target.Y, adjacent.X, adjacent.Y)
                    )
            )
                continue;
            if (
                attackPointRuns.Values.Any(other =>
                    !ReferenceEquals(other, run)
                    && other.SlotNumber >= 0
                    && Math.Pow(other.Slot.X - at.X, 2) + Math.Pow(other.Slot.Y - at.Y, 2) < 38 * 38
                    && Math.Abs(other.Slot.Z - at.Z) < 72
                )
            )
                continue;
            // Check the whole footprint on ramps. Players are queue members, not
            // floor or walls. The actual knife lane is checked before swinging.
            if (
                !SupportedFoot(pawn, at.X, at.Y, point.Z, 20, out float floor, radius: 16)
                || Math.Abs(floor + 2 - point.Z) > 18
            )
                continue;
            at.Z = floor + 2;
            var fit = Trace.TraceHullShape(
                at,
                at,
                new Vector(-16, -16, 0),
                new Vector(16, 16, 72),
                pawn,
                ladderGeometry
            );
            if (fit.IsAllSolid || FrontBotWaiting(run, origin, at))
                continue;
            if (target.EntityClass == "func_breakable" && run.Route.Graph.AttackGroups[node].Length > 1)
            {
                // Assist the neighboring panel without changing the route cursor.
                run.Contact = LaneContact(pawn, point, at);
                if (node != run.Node && run.Contact == null)
                    continue;
                if (node != run.Node)
                    run.KnownTarget = null;
                run.Node = node;
            }
            run.Slot = at;
            run.SlotNumber = slot;
            run.LastGoal = -100;
            Console.WriteLine(
                $"[ZRNavigation] ATTACK SLOT bot={run.Route.Bot.PlayerName}; point={run.Node + 1}; slot={slot}; position={at}"
            );
            return true;
        }
        return false;
    }

    private void WaitBehindFrontRow(AttackRun run, CCSPlayerPawn pawn, Vector origin, float now)
    {
        var route = run.Route;
        var group = route.Graph.AttackGroups[run.Node];
        int queue = 0;
        foreach (var other in attackPointRuns.Values)
        {
            if (other == run)
                break;
            if (other.SlotNumber < 0 && group.Contains(other.Node))
                queue++;
        }
        // Use the center of the gate for every rank. Measuring from each
        // attacker's panel made the rear rows swivel across nearby ledges.
        var point = route.Traversal[run.QueueCenter];
        var target = point.Attack!;
        float dx = point.X - target.X,
            dy = point.Y - target.Y;
        float length = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
        float back = 72 + 40 * (queue / 3),
            side = (queue % 3 - 1) * 42;
        var wait = new Vector(
            point.X + (dx * back - dy * side) / length,
            point.Y + (dy * back + dx * side) / length,
            point.Z
        );
        if ((pawn.Flags & 1) != 0 && pawn.Bot != null)
        {
            if (!ClearLandingPath(pawn, origin, wait, maxDrop: 42))
                wait = new Vector(origin.X, origin.Y, origin.Z);
            cornerInputs[pawn.Handle] = new(route.Bot, wait, now, 14, true);
        }
    }

    private static int NearestAllowedRoutePoint(AutomaticRoute route, Vector at)
    {
        int result = -1;
        double best = 768 * 768;
        for (int i = 0; i < route.Points.Length; i++)
        {
            if (!route.Cursor.CanRejoin(i))
                continue;
            var p = route.Points[i];
            if (Math.Abs(p.Z - at.Z) > 128)
                continue;
            double distance = Math.Pow(p.X - at.X, 2) + Math.Pow(p.Y - at.Y, 2) + 4 * Math.Pow(p.Z - at.Z, 2);
            if (distance < best)
            {
                result = i;
                best = distance;
            }
        }
        return result;
    }

    private bool UpdateAttackPointRoute(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        if (pawn.Bot == null || pawn.AbsOrigin is not { } origin)
            return false;
        if (attackPointRuns.TryGetValue(pawn.Handle, out var run) && !ReferenceEquals(run.Route, route))
        {
            RemoveBreakable(pawn);
            attackPointRuns.Remove(pawn.Handle);
            run = null;
        }
        if (run == null)
        {
            if (
                route.LadderActive
                || jumpSequences.ContainsKey(pawn.Handle)
                || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            )
                return false;
            if (route.Finished || route.Traversal[route.Cursor.TargetIndex].Movement != "attack")
                return false;
            int node = route.Cursor.TargetIndex;
            var p = route.Points[node];
            if (
                Math.Pow(p.X - origin.X, 2) + Math.Pow(p.Y - origin.Y, 2)
                    > Math.Pow(Config.WaypointRadius + 96, 2)
                || Math.Abs(p.Z - origin.Z) > 96
            )
                return false;
            run = BeginAttackPoint(route, node);
            attackPointRuns[pawn.Handle] = run;
        }
        var station = route.Points[run.Node];
        if (
            RouteAttack.ReturnAnchorLost(origin.X, origin.Y, origin.Z, station.X, station.Y, station.Z)
            || Math.Abs(origin.Z - station.Z) > 96 && run.Cycle.Phase == AttackPhase.Approach
        )
        {
            RemoveBreakable(pawn);
            attackPointRuns.Remove(pawn.Handle);
            route.LastIssue = -100;
            route.LastProgress = now;
            int nearest = NearestAllowedRoutePoint(route, origin);
            if (nearest >= 0 && route.Cursor.RecoverAt(nearest))
            {
                Console.WriteLine(
                    $"[ZRNavigation] ATTACK RETURN ABANDONED bot={route.Bot.PlayerName}; old_point={run.Node + 1}; rejoin={nearest + 1}; backward_limit={GraphCursor.BackwardPointLimit}; position={origin}"
                );
            }
            else
            {
                route.RecoveryWaiting = true;
                InvokeMoveTo(pawn.Bot, origin.X, origin.Y, origin.Z, RouteType.Fastest);
                route.LastIssue = now;
                Console.WriteLine(
                    $"[ZRNavigation] ATTACK RETURN ABANDONED bot={route.Bot.PlayerName}; old_point={run.Node + 1}; no_nearby_allowed_rejoin=True; backward_limit={GraphCursor.BackwardPointLimit}"
                );
            }
            return route.RecoveryWaiting;
        }
        cornerInputs.Remove(pawn.Handle);
        bool hasSlot = TryAttackSlot(run, pawn, origin, now);
        var marked = route.Traversal[run.Node];
        if (hasSlot && run.Contact != null && run.KnownTarget is { IsValid: false })
            run.Contact = LaneContact(pawn, marked, run.Slot);
        var target = run.Contact ?? marked.Attack!;
        route.Pursuing = false;
        route.LastProgress = now;
        route.GroundProgress = now;
        var eye = new Vector(origin.X, origin.Y, origin.Z + pawn.ViewOffset.Z);
        float ex = target.X - eye.X,
            ey = target.Y - eye.Y,
            ez = target.Z - eye.Z,
            range = MathF.Sqrt(ex * ex + ey * ey + ez * ez);
        float scale = range > 0 ? (range + 8) / range : 1;
        var end = new Vector(eye.X + ex * scale, eye.Y + ey * scale, eye.Z + ez * scale);
        // The saved contact is exact: an 8-unit hull can strike a door frame before the marked panel.
        bool panel = route.Graph.AttackGroups[run.Node].Length > 1 && target.EntityClass == "func_breakable";
        // A queue can obscure a broken panel. Test geometry independently,
        // keeping KnifeLaneBlocked as the teammate check before every swing.
        bool sidePanel = RouteAttack.SidePanel(route.Graph, run.Node);
        var collision = panel || sidePanel ? ladderGeometry : jumpCollision;
        var trace = Trace.TraceEndShape(eye, end, pawn, collision);
        var raw = trace.HitEntity();
        var hit = raw.IsValid ? raw.As<CBaseEntity>() : null;
        bool Matches(CBaseEntity? entity) =>
            entity is { IsValid: true }
            && entity.DesignerName == target.EntityClass
            && (string.IsNullOrEmpty(target.EntityName) || entity.Entity?.Name == target.EntityName);
        // The marked board may be gone while another board still blocks
        // the feet or head. Stay on this lane and respect any saved name.
        bool missedFace =
            !trace.IsAllSolid
            && (
                !trace.DidHit()
                || (panel || sidePanel)
                    && AttackSpacing.WorldBehindPanel(hit?.DesignerName, trace.Fraction * (range + 8), range)
            );
        if (panel && missedFace)
        {
            foreach (int height in new[] { 28, 62, 16 })
            {
                var at = new Vector(end.X, end.Y, marked.Z + height);
                var part = Trace.TraceEndShape(eye, at, pawn, ladderGeometry);
                var piece = part.HitEntity();
                if (!piece.IsValid || !Matches(piece.As<CBaseEntity>()))
                    continue;
                var board = piece.As<CBaseEntity>();
                if (!BreakableObstacle.Eligible(board.DesignerName, board.Health, board.TakesDamage))
                    continue;
                hit = board;
                trace = part;
                range = (new Vector(trace.EndPos.X, trace.EndPos.Y, trace.EndPos.Z) - eye).Length();
                break;
            }
        }
        if (!Matches(hit) && hit?.DesignerName != "player")
        {
            var wide = Trace.TraceHullShape(
                eye,
                end,
                new Vector(-8, -8, -8),
                new Vector(8, 8, 8),
                pawn,
                collision
            );
            var wr = wide.HitEntity();
            var wh = wr.IsValid ? wr.As<CBaseEntity>() : null;
            if (Matches(wh))
            {
                trace = wide;
                hit = wh;
            }
        }
        run.LastTrace =
            $"position={origin}; slot={run.Slot}; range={range:F1}; trace_hit={trace.DidHit()}; solid={trace.IsAllSolid}; hit={(hit is { IsValid: true } ? hit.DesignerName : "world/none")}; hit_health={(hit is { IsValid: true } ? hit.Health : 0)}; hit_end={trace.EndPos}; target={target.X:F1},{target.Y:F1},{target.Z:F1}";
        bool same = Matches(hit);
        bool hitDoor = TryDoor(hit, out var doorInfo);
        // A destructible cover can disappear and reveal the real door. Adopt only that interactive entity, never a wall/player.
        if (
            hitDoor
            && !sidePanel
            && (
                target.EntityClass.StartsWith("func_breakable", StringComparison.Ordinal)
                || target.EntityClass.StartsWith("func_door", StringComparison.Ordinal)
                || target.EntityClass == "prop_door_rotating"
            )
        )
        {
            if (run.KnownTarget?.Handle != hit!.Handle)
            {
                run.Cycle = new AttackCycle();
                run.DoorUseSent = false;
                run.LastGoal = -100;
            }
            same = true;
            run.KnownTarget = hit;
        }
        else if (same)
            run.KnownTarget = hit;
        bool knownDoor = TryDoor(run.KnownTarget, out var knownInfo);
        run.WaitingGate = knownDoor && knownInfo.Blocking;
        run.DoorState = knownDoor ? knownInfo.State : "none";
        bool gone =
            run.KnownTarget is { IsValid: false }
            || missedFace && !same && !run.WaitingGate
            || sidePanel && hitDoor && range - trace.Fraction * (range + 8) <= 8;
        if (gone)
        {
            route.Cursor.SealAttackPassage();
            RemoveBreakable(pawn);
            attackPointRuns.Remove(pawn.Handle);
            route.LastIssue = -100;
            return false;
        }
        if (!hasSlot)
        {
            RemoveBreakable(pawn);
            WaitBehindFrontRow(run, pawn, origin, now);
            return true;
        }
        float slotDistance = MathF.Sqrt(
            MathF.Pow(origin.X - run.Slot.X, 2) + MathF.Pow(origin.Y - run.Slot.Y, 2)
        );
        bool knife = ObstacleKnifePulse.IsKnife(ActiveKnifeWeaponName(pawn));
        // Check the knife lane on the route timer. Only the rear bot yields.
        if (now < run.YieldUntil)
        {
            RemoveBreakable(pawn);
            return true;
        }
        bool crowded = range <= 96 && KnifeLaneBlocked(pawn, origin, ex, ey);
        if (
            crowded
            && run.Cycle.Phase == AttackPhase.Attack
            && now >= run.RetryYield
            && (pawn.Flags & 1) != 0
        )
        {
            run.RetryYield = now + 1.5f;
            float scaleBack = 36 / MathF.Max(1, MathF.Sqrt(ex * ex + ey * ey));
            var back = new Vector(origin.X - ex * scaleBack, origin.Y - ey * scaleBack, origin.Z + 2);
            var sweep = Trace.TraceHullShape(
                new Vector(origin.X, origin.Y, origin.Z + 2),
                back,
                new Vector(-16, -16, 0),
                new Vector(16, 16, 70),
                pawn,
                jumpCollision
            );
            var floor = Trace.TraceEndShape(
                back,
                new Vector(back.X, back.Y, origin.Z - 16),
                pawn,
                jumpCollision
            );
            if (
                !sweep.DidHit()
                && !sweep.IsAllSolid
                && floor.DidHit()
                && !floor.IsAllSolid
                && floor.Normal.Z >= .7f
                && !(floor.HitEntity().IsValid && floor.HitEntity().DesignerName == "player")
            )
            {
                RemoveBreakable(pawn);
                run.YieldUntil = now + .4f;
                run.LastGoal = -100;
                InvokeMoveTo(pawn.Bot, back.X, back.Y, floor.EndPos.Z, RouteType.Fastest);
                return true;
            }
        }
        bool clearShot = !crowded && same && range <= (knownDoor ? 96 : 62) && knife;
        var weapon = pawn.WeaponServices?.ActiveWeapon.Value;
        int primary = weapon?.NextPrimaryAttackTick ?? 0;
        Vector? next = run.Next >= 0 ? route.Points[run.Next] : null;
        bool passed =
            next != null
            && RouteAttack.Passed(
                origin.X,
                origin.Y,
                origin.Z,
                marked.X,
                marked.Y,
                marked.Z,
                next.X,
                next.Y,
                next.Z
            )
            && RouteAttack.CrossedFace(origin.X, origin.Y, marked.X, marked.Y, target);
        if (passed)
        {
            var passage = Trace.TraceEndShape(
                new Vector(origin.X, origin.Y, origin.Z + 36),
                new Vector(next!.X, next.Y, next.Z + 36),
                pawn,
                jumpCollision
            );
            passed = !passage.DidHit() && !passage.IsAllSolid;
        }
        run.LastTrace +=
            $"; primary_tick={primary}; knife={knife}; clear_shot={clearShot}; slot_distance={slotDistance:F1}";
        var before = run.Cycle.Phase;
        // The hull search already checks the exit every second. Don't
        // abandon a productive lane for a native path through a solid gate.
        bool productive =
            panel
            && !knownDoor
            && clearShot
            && productiveBotAttacks.TryGetValue(pawn.Handle, out var damagedAt)
            && now - damagedAt <= 2
            && RouteAttack.PassageExit(route.Graph, run.Node) >= 0;
        run.Cycle.Update(
            now,
            slotDistance <= (knownDoor ? 48 : 18) && Math.Abs(origin.Z - run.Slot.Z) < 32,
            clearShot,
            primary,
            passed,
            gone,
            run.WaitingGate,
            productive
        );
        if (before != run.Cycle.Phase)
            Console.WriteLine(
                $"[ZRNavigation] ATTACK POINT bot={route.Bot.PlayerName}; point={run.Node + 1}; phase={run.Cycle.Phase}; swings={run.Cycle.Swings}; group={route.Graph.AttackGroups[run.Node].Length}"
            );
        if (run.Cycle.Phase == AttackPhase.Complete)
        {
            route.Cursor.SealAttackPassage();
            RemoveBreakable(pawn);
            attackPointRuns.Remove(pawn.Handle);
            route.LastIssue = -100;
            route.LastProgress = now;
            return false;
        }
        if (run.Cycle.Phase == AttackPhase.Return && before == AttackPhase.Probe)
        {
            var group = route.Graph.AttackGroups[run.Node];
            if (group.Length > 1)
            {
                int node = group[(Array.IndexOf(group, run.Node) + 1) % group.Length];
                if (route.Cursor.RecoverAt(node))
                {
                    RemoveBreakable(pawn);
                    attackPointRuns[pawn.Handle] = BeginAttackPoint(route, node);
                    return true;
                }
            }
        }
        if (run.Cycle.Phase is AttackPhase.Attack or AttackPhase.WaitInteraction && clearShot)
        {
            if (jumpSequences.Remove(pawn.Handle, out var jump))
                ClearJumpSequence(pawn, jump);
            breakableInputs[pawn.Handle] = new(
                route.Bot,
                hit!.Handle,
                hit.DesignerName,
                hit.Health,
                new Vector(trace.EndPos.X, trace.EndPos.Y, trace.EndPos.Z),
                now,
                true,
                !knownDoor || knownInfo.UseAllowed && !run.DoorUseSent,
                run.Cycle.Phase != AttackPhase.WaitInteraction
            );
            return true;
        }
        RemoveBreakable(pawn);
        if (panel && run.Cycle.Phase == AttackPhase.Probe)
        {
            int exit = RouteAttack.PassageExit(route.Graph, run.Node);
            if (exit >= 0)
                next = route.Points[exit];
        }
        Vector goal = run.Cycle.Phase == AttackPhase.Probe && next != null ? next : run.Slot;
        if (
            panel
            && run.Cycle.Phase != AttackPhase.Probe
            && (pawn.Flags & 1) != 0
            && ClearLandingPath(pawn, origin, goal)
        )
        {
            cornerInputs[pawn.Handle] = new(route.Bot, goal, now, 6, true);
            return true;
        }
        if (now - run.LastGoal >= .35f || before != run.Cycle.Phase)
        {
            InvokeMoveTo(pawn.Bot, goal.X, goal.Y, goal.Z, RouteType.Fastest);
            run.LastGoal = now;
        }
        return true;
    }
}
