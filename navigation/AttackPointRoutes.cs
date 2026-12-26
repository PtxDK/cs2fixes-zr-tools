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
        };
    }

    private bool TryAttackSlot(AttackRun run, CCSPlayerPawn pawn, float now)
    {
        if (run.SlotNumber >= 0)
            return true;
        if (now - run.LastSlot < .5f)
            return run.SlotNumber >= 0;
        run.LastSlot = now;
        var point = run.Route.Traversal[run.Node];
        var target = point.Attack!;
        for (int slot = 0; slot < 3; slot++)
        {
            var xy = RouteAttack.Slot(target.X, target.Y, point.X, point.Y, slot);
            var at = new Vector(xy.X, xy.Y, point.Z);
            if (
                slot != 0
                && run.Route.Graph.AttackGroups[run.Node]
                    .Any(i =>
                        i != run.Node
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
            var ground = Trace.TraceEndShape(
                new Vector(at.X, at.Y, at.Z + 24),
                new Vector(at.X, at.Y, at.Z - 64),
                pawn,
                jumpCollision
            );
            if (
                !ground.DidHit()
                || ground.IsAllSolid
                || ground.Normal.Z < .5f
                || ground.HitEntity().IsValid && ground.HitEntity().DesignerName == "player"
            )
                continue;
            if (Math.Abs(ground.EndPos.Z + 2 - point.Z) > 18)
                continue;
            at.Z = ground.EndPos.Z + 2;
            var fit = Trace.TraceHullShape(
                at,
                at,
                new Vector(-16, -16, 0),
                new Vector(16, 16, 72),
                pawn,
                jumpCollision
            );
            if (fit.IsAllSolid)
                continue;
            if (KnifeLaneBlocked(pawn, at, target.X - at.X, target.Y - at.Y))
                continue;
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
            // Put a second attacker on a neighboring breakable before
            // filling the angled slots. Never skip a switch or a fork.
            if (
                run.Next >= 0
                && route.Graph.Next[node].Length == 1
                && RouteAttack.AdjacentPanels(route.Traversal[node], route.Traversal[run.Next])
                && attackPointRuns.Values.Any(other => other.Node == node && other.SlotNumber >= 0)
                && !attackPointRuns.Values.Any(other => other.Node == run.Next)
            )
                run = BeginAttackPoint(route, run.Next);
            attackPointRuns[pawn.Handle] = run;
        }
        var station = route.Points[run.Node];
        if (RouteAttack.ReturnAnchorLost(origin.X, origin.Y, origin.Z, station.X, station.Y, station.Z))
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
        var marked = route.Traversal[run.Node];
        var target = marked.Attack!;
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
        bool panel =
            route.Graph.AttackGroups[run.Node].Length > 1
            && target.EntityClass == "func_breakable"
            && !string.IsNullOrEmpty(target.EntityName);
        // A queue can obscure a broken panel. Test geometry independently,
        // keeping KnifeLaneBlocked as the teammate check before every swing.
        var trace = Trace.TraceEndShape(eye, end, pawn, panel ? ladderGeometry : jumpCollision);
        var raw = trace.HitEntity();
        var hit = raw.IsValid ? raw.As<CBaseEntity>() : null;
        bool Matches(CBaseEntity? entity) =>
            entity is { IsValid: true }
            && entity.DesignerName == target.EntityClass
            && (string.IsNullOrEmpty(target.EntityName) || entity.Entity?.Name == target.EntityName);
        // The marked board may be gone while another board still blocks
        // the feet or head. Only follow pieces of the same named breakable.
        if (panel && !trace.DidHit() && !trace.IsAllSolid)
        {
            foreach (int height in new[] { 16, 66 })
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
                jumpCollision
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
            run.KnownTarget is { IsValid: false } || !trace.DidHit() && !trace.IsAllSolid && !run.WaitingGate;
        if (gone)
        {
            route.Cursor.SealAttackPassage();
            RemoveBreakable(pawn);
            attackPointRuns.Remove(pawn.Handle);
            route.LastIssue = -100;
            return false;
        }
        if (!TryAttackSlot(run, pawn, now))
        {
            RemoveBreakable(pawn);
            var basePoint = route.Points[run.Node];
            var group = attackPointRuns.Values.Where(v => v.SlotNumber < 0).ToArray();
            int queue = Array.IndexOf(group, run);
            float dx = basePoint.X - target.X,
                dy = basePoint.Y - target.Y,
                len = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
            dx /= len;
            dy /= len;
            var wait = new Vector(
                basePoint.X + dx * (80 + 40 * (queue / 3)) - dy * ((queue % 3) - 1) * 42,
                basePoint.Y + dy * (80 + 40 * (queue / 3)) + dx * ((queue % 3) - 1) * 42,
                basePoint.Z
            );
            if (now - run.LastGoal >= 1)
            {
                InvokeMoveTo(pawn.Bot, wait.X, wait.Y, wait.Z, RouteType.Fastest);
                run.LastGoal = now;
            }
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
        run.Cycle.Update(
            now,
            slotDistance <= (knownDoor ? 48 : 18) && Math.Abs(origin.Z - run.Slot.Z) < 32,
            clearShot,
            primary,
            passed,
            gone,
            run.WaitingGate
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
        Vector goal = run.Cycle.Phase == AttackPhase.Probe && next != null ? next : run.Slot;
        if (now - run.LastGoal >= .35f || before != run.Cycle.Phase)
        {
            InvokeMoveTo(pawn.Bot, goal.X, goal.Y, goal.Z, RouteType.Fastest);
            run.LastGoal = now;
        }
        return true;
    }
}
