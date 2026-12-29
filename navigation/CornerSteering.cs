using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace BotNav;

public partial class BotNavPlugin
{
    private sealed record CornerInput(
        CCSPlayerController Bot,
        Vector Goal,
        float Sampled,
        float StopRadius = 12,
        bool DirectWalk = false,
        bool VerifiedDrop = false
    );

    private readonly Dictionary<nint, CornerInput> cornerInputs = new();
    private readonly Dictionary<nint, string> cornerNotes = new();

    private bool TrySupportedApproach(
        CCSPlayerPawn pawn,
        Vector origin,
        Vector goal,
        float now,
        CCSPlayerController bot,
        bool terminal,
        bool corridor = false,
        bool directWalk = false
    )
    {
        float dx = goal.X - origin.X,
            dy = goal.Y - origin.Y,
            distance = MathF.Sqrt(dx * dx + dy * dy);
        if (distance > (terminal ? 640 : 420) || Math.Abs(goal.Z - origin.Z) > 22 || (pawn.Flags & 1) == 0)
            return false;
        // A finished bot can still drift under native navigation. Hold locally until pursuit starts.
        if (terminal && distance <= 56)
        {
            cornerNotes[pawn.Handle] = "holding route endpoint";
            cornerInputs[pawn.Handle] = new(bot, goal, now, 56);
            return true;
        }
        if (distance < 12)
            return false;
        // Called by the route update, never by the per-tick input writer.
        bool Dynamic(Vector at)
        {
            var tr = Trace.TraceHullShape(
                new Vector(at.X, at.Y, at.Z + 12),
                new Vector(at.X, at.Y, at.Z - 16),
                new Vector(-6, -6, 0),
                new Vector(6, 6, 2),
                pawn,
                ladderGeometry
            );
            if (!tr.DidHit() || tr.IsAllSolid || tr.Normal.Z < .65f)
                return false;
            var e = tr.HitEntity();
            return e.IsValid
                && e.DesignerName
                    is "func_physbox"
                        or "func_breakable"
                        or "func_brush"
                        or "func_movelinear"
                        or "func_door";
        }
        if (!corridor && !terminal && !Dynamic(goal) && !Dynamic(origin))
            return false;
        // A marker may sit slightly above a walkable step. Give the trace
        // a seam tolerance, then check the actual rise of each support.
        const float step = 18.25f;
        var body = Trace.TraceHullShape(
            new Vector(origin.X, origin.Y, origin.Z + step),
            new Vector(goal.X, goal.Y, goal.Z + step),
            new Vector(-15.9f, -15.9f, 0),
            new Vector(15.9f, 15.9f, 54),
            pawn,
            ladderGeometry
        );
        if (body.DidHit() || body.IsAllSolid)
            return false;
        // Check the actual deck each update. A removed segment must invalidate steering immediately.
        int steps = (int)MathF.Ceiling(distance / 32);
        float floor = origin.Z;
        for (int i = 1; i <= steps; i++)
        {
            float f = (float)i / steps,
                x = origin.X + f * dx,
                y = origin.Y + f * dy;
            var tr = Trace.TraceHullShape(
                new Vector(x, y, floor + step),
                new Vector(x, y, floor - 18),
                new Vector(-8, -8, 0),
                new Vector(8, 8, 2),
                pawn,
                ladderGeometry
            );
            if (!tr.DidHit() || tr.IsAllSolid || tr.Normal.Z < .65f || tr.EndPos.Z - floor > 18.05f)
                return false;
            floor = tr.EndPos.Z;
        }
        if (Math.Abs(floor - goal.Z) > 18)
            return false;
        cornerNotes[pawn.Handle] =
            corridor ? "supported obstacle bypass"
            : terminal ? "returning to route endpoint"
            : "supported dynamic floor";
        cornerInputs[pawn.Handle] = new(bot, goal, now, terminal ? 56 : 12, directWalk);
        return true;
    }

    private bool MissingLanding(CCSPlayerPawn pawn, Vector origin, Vector point)
    {
        if (
            point.Z - origin.Z < 24
            || Math.Pow(point.X - origin.X, 2) + Math.Pow(point.Y - origin.Y, 2) > 420 * 420
        )
            return false;
        var floor = Trace.TraceHullShape(
            new Vector(point.X, point.Y, point.Z + 12),
            new Vector(point.X, point.Y, point.Z - 18),
            new Vector(-12, -12, 0),
            new Vector(12, 12, 2),
            pawn,
            ladderGeometry
        );
        return !floor.IsAllSolid && !floor.DidHit();
    }

    private bool ClearLandingPath(
        CCSPlayerPawn pawn,
        Vector origin,
        Vector goal,
        bool ramp = false,
        float maxDrop = 18
    )
    {
        float dx = goal.X - origin.X,
            dy = goal.Y - origin.Y,
            d = MathF.Sqrt(dx * dx + dy * dy);
        if (d > 640 || (!ramp && Math.Abs(goal.Z - origin.Z) > 80))
            return false;

        // A climb only needs the next quarter-second of footing. Check at
        // most seven steps and use the same hull width for feet and body.
        float span = ramp ? Math.Min(d, 112) : d;
        int steps = Math.Max(1, (int)MathF.Ceiling(span / (ramp ? 16 : 28)));
        if (span < d)
        {
            dx *= span / d;
            dy *= span / d;
        }
        float x = origin.X,
            y = origin.Y,
            z = origin.Z;
        for (int j = 1; j <= steps; j++)
        {
            float nx = origin.X + dx * j / steps,
                ny = origin.Y + dy * j / steps;
            if (
                !SupportedFoot(pawn, nx, ny, z, maxDrop, out float nz, ramp ? 16 : 6)
                || nz - z > 18
                || z - nz > maxDrop
            )
                return false;
            float high = Math.Max(z, nz);
            var body = Trace.TraceHullShape(
                new Vector(x, y, high + 2),
                new Vector(nx, ny, high + 2),
                new Vector(-16, -16, 0),
                new Vector(16, 16, 70),
                pawn,
                ladderGeometry
            );
            if (body.DidHit() || body.IsAllSolid)
                return false;
            if (z - nz > 18)
            {
                var landing = Trace.TraceHullShape(
                    new Vector(nx, ny, z + 2),
                    new Vector(nx, ny, nz + 2),
                    new Vector(-16, -16, 0),
                    new Vector(16, 16, 70),
                    pawn,
                    ladderGeometry
                );
                if (landing.IsAllSolid || landing.DidHit())
                    return false;
            }
            x = nx;
            y = ny;
            z = nz;
        }
        return span < d || Math.Abs(z - goal.Z) <= 18;
    }

    private bool SupportedFoot(
        CCSPlayerPawn pawn,
        float x,
        float y,
        float z,
        float drop,
        out float floor,
        float radius = 6
    )
    {
        var tr = Trace.TraceHullShape(
            new Vector(x, y, z + 20),
            new Vector(x, y, z - drop),
            new Vector(-radius, -radius, 0),
            new Vector(radius, radius, 2),
            pawn,
            ladderGeometry
        );
        floor = tr.EndPos.Z;
        return tr.DidHit() && !tr.IsAllSolid && tr.Normal.Z >= .6f;
    }

    private bool IsNarrowApproach(AutomaticRoute route, CCSPlayerPawn pawn, Vector origin, Vector dest)
    {
        if (
            (pawn.Flags & 1) == 0
            || pawn.WaterLevel > .4f
            || route.Traversal[route.Cursor.TargetIndex].Movement is not ("walk" or "lock" or "ride")
        )
            return false;
        float dz = dest.Z - origin.Z;
        if (dz > 32 || dz < -168 || Math.Pow(dest.X - origin.X, 2) + Math.Pow(dest.Y - origin.Y, 2) < 48 * 48)
            return false;
        var center = RouteTerrain.Ahead(origin.X, origin.Y, dest.X, dest.Y, 42);
        if (!SupportedFoot(pawn, center.X, center.Y, origin.Z, 42, out float floor))
            return false;
        bool Side(float offset)
        {
            var pt = RouteTerrain.Ahead(origin.X, origin.Y, dest.X, dest.Y, 42, offset);
            return SupportedFoot(pawn, pt.X, pt.Y, floor, 30, out _);
        }
        return RouteTerrain.Narrow(true, Side(80), Side(-80));
    }

    private bool GuideTerrain(
        AutomaticRoute route,
        CCSPlayerPawn pawn,
        Vector origin,
        Vector goal,
        float now,
        bool stalled
    )
    {
        if ((pawn.Flags & 1) == 0 || pawn.WaterLevel > .4f)
            return false;
        float dx = goal.X - origin.X,
            dy = goal.Y - origin.Y,
            d = MathF.Sqrt(dx * dx + dy * dy),
            dz = goal.Z - origin.Z;
        if (d < 32 || d > 800 || dz > 72 || dz < -168)
            return false;
        bool down = dz < -22 && -dz < d * .9f;
        bool up = dz > 18 && d <= 210;
        if (!stalled && !route.NarrowLane && !down && !up)
            return false;
        var end = RouteTerrain.Ahead(origin.X, origin.Y, goal.X, goal.Y, down ? 110 : 144);
        bool Blocked(float h, float height)
        {
            var hit = Trace.TraceHullShape(
                new Vector(origin.X, origin.Y, origin.Z + h),
                new Vector(end.X, end.Y, origin.Z + h),
                new Vector(-13, -13, 0),
                new Vector(13, 13, height),
                pawn,
                ladderGeometry
            );
            return hit.DidHit() || hit.IsAllSolid;
        }
        // A rising ramp intersects a horizontal hull like a low wall.
        // Walk it when every step is supported, before considering a jump.
        if (
            up
            && route.Traversal[route.Cursor.TargetIndex].Movement == "walk"
            && ClearLandingPath(pawn, origin, goal)
        )
        {
            cornerInputs[pawn.Handle] = new(route.Bot, goal, now, 12, true);
            return true;
        }
        if (Blocked(18, 34))
        {
            if (
                up
                && d <= 155
                && RouteTerrain.LowObstacle(
                    true,
                    Blocked(74, 54),
                    SupportedFoot(pawn, goal.X, goal.Y, goal.Z, 16, out _)
                )
                && StartJumpPulse(route.Bot, true, dx / d, dy / d, planned: true)
            )
            {
                jumpSequences[pawn.Handle].TakeoffPoint = -1;
                return true;
            }
            if (!stalled || now < route.NextBypass || Math.Abs(dz) > 20)
                return false;
            route.NextBypass = now + .75f;
            // Probe both sides in route-relative coordinates. Never sidestep without support.
            foreach (float side in new[] { 56f, -56, 100, -100, 156, -156 })
            {
                var pt = RouteTerrain.Ahead(origin.X, origin.Y, goal.X, goal.Y, 40, side);
                if (
                    TrySupportedApproach(
                        pawn,
                        origin,
                        new Vector(pt.X, pt.Y, origin.Z),
                        now,
                        route.Bot,
                        false,
                        true
                    )
                )
                    return true;
            }
            return false;
        }
        if (up || !route.NarrowLane && !down)
            return false;
        float floor = origin.Z;
        for (int i = 1; i <= 6; i++)
        {
            float f = i / 6f;
            if (
                SupportedFoot(
                    pawn,
                    origin.X + (end.X - origin.X) * f,
                    origin.Y + (end.Y - origin.Y) * f,
                    floor,
                    down ? 42 : 19,
                    out floor
                )
            )
                continue;
            if (!route.NarrowLane)
                return false;
            float safe = RouteTerrain.SafeFraction(i, 6);
            cornerNotes[pawn.Handle] = "unsupported span";
            cornerInputs[pawn.Handle] = new(
                route.Bot,
                new Vector(
                    origin.X + (end.X - origin.X) * safe,
                    origin.Y + (end.Y - origin.Y) * safe,
                    origin.Z
                ),
                now,
                safe == 0 ? 256 : 10
            );
            return true;
        }
        cornerNotes[pawn.Handle] = "supported lane";
        cornerInputs[pawn.Handle] = new(route.Bot, new Vector(end.X, end.Y, floor), now, 8);
        return true;
    }

    private void UpdateCornerSteering(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        bool continuing =
            cornerInputs.TryGetValue(pawn.Handle, out var previous)
            && now - previous.Sampled <= .6f
            && ReferenceEquals(previous.Goal, route.Points[route.Cursor.TargetIndex]);
        cornerInputs.Remove(pawn.Handle);
        cornerNotes[pawn.Handle] = "not eligible for a short visible walk approach";
        if (
            route.Pursuing
            || route.LadderActive
            || route.Traversal[route.Cursor.TargetIndex].Movement
                is not ("walk" or "slow" or "try" or "lock" or "ride" or "jump" or "stack" or "wait")
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || pawn.AbsOrigin is not { } origin
            || breakableInputs.ContainsKey(pawn.Handle)
            || crouchInputs.ContainsKey(pawn.Handle)
            || swimmingInputs.ContainsKey(pawn.Handle)
            || jumpSequences.ContainsKey(pawn.Handle)
        )
            return;
        // Keep the approach on the recorded line instead of cutting across the bridge bends.
        var waypoint = route.Points[route.Cursor.TargetIndex];
        bool stalled = route.DirectApproach.Observe(
            now,
            route.Cursor.TargetIndex,
            origin.X,
            origin.Y,
            origin.Z
        );
        // A slow corner still needs a heading. Retain the walk button and
        // only own the approach if the full corridor and floor are supported.
        if (route.Traversal[route.Cursor.TargetIndex].Movement == "slow")
        {
            if (Math.Abs(waypoint.Z - origin.Z) <= 18)
                TrySupportedApproach(pawn, origin, waypoint, now, route.Bot, false, true);
            return;
        }
        // Keep the pack aligned when approaching a gathering point on a ledge.
        // Never jump or sidestep to the marker. Only override native guidance on a
        // short, supported approach. UpdateWaitPoint handles the hold itself.
        if (route.Traversal[route.Cursor.TargetIndex].Movement is "stack" or "wait")
        {
            if (
                Math.Abs(waypoint.Z - origin.Z) <= 18
                && Math.Pow(waypoint.X - origin.X, 2) + Math.Pow(waypoint.Y - origin.Y, 2) <= 288 * 288
            )
                TrySupportedApproach(pawn, origin, waypoint, now, route.Bot, false, true);
            return;
        }
        // Native navigation sometimes stops short of a marked takeoff on a ramp.
        // Follow a supported downhill run-up before the bot starts obstacle recovery.
        if (route.Traversal[route.Cursor.TargetIndex].Movement == "jump")
        {
            if (pendingTakeoffs.ContainsKey(pawn.Handle))
            {
                // Keep a level ladder dismount on its line until the marked takeoff.
                int prior = route.Cursor.LastReached;
                bool fromLadder =
                    prior >= 0
                    && route.Traversal[prior].Movement == "ladder"
                    && Math.Abs(waypoint.Z - origin.Z) <= 18;
                cornerInputs[pawn.Handle] = new(route.Bot, waypoint, now, 0, fromLadder);
                return;
            }
            if (
                stalled
                || continuing
                || route.TakeoffApproachUntil > now
                || origin.Z - waypoint.Z is > 6 and <= 64
            )
            {
                float gapX = waypoint.X - origin.X,
                    gapY = waypoint.Y - origin.Y;
                float gap = MathF.Sqrt(gapX * gapX + gapY * gapY);
                if (gap is > 28 and <= 300 && Math.Abs(waypoint.Z - origin.Z) <= 64)
                {
                    float step = Math.Min(96, gap);
                    var aim = RouteTerrain.Ahead(origin.X, origin.Y, waypoint.X, waypoint.Y, step);
                    var partialGoal = new Vector(
                        aim.X,
                        aim.Y,
                        origin.Z + (waypoint.Z - origin.Z) * step / gap
                    );
                    if (
                        TrySupportedApproach(pawn, origin, partialGoal, now, route.Bot, false, true)
                        || (
                            waypoint.Z < origin.Z - 22
                            && GuideTerrain(route, pawn, origin, waypoint, now, false)
                        )
                    )
                        route.TakeoffApproachUntil = now + .55f;
                }
            }
            return;
        }
        // On a short landing the next walk marker can sit inside the ladder face.
        // Steer to a supported spot just in front of it before handing off to the climb.
        int index = route.Cursor.TargetIndex;
        if (
            !route.Finished
            && route.Inclined[index]
            && route
                .Graph.Next[index]
                .Any(n => route.Traversal[n].Movement == "ladder" && !route.Graph.DescendingLadders[n])
        )
        {
            float deckX = waypoint.X - origin.X,
                deckY = waypoint.Y - origin.Y,
                d = MathF.Sqrt(deckX * deckX + deckY * deckY);
            if (
                d is > 36 and <= 144
                && MathF.Abs(waypoint.Z - origin.Z) <= 20
                && TrySupportedApproach(
                    pawn,
                    origin,
                    new Vector(waypoint.X - 20 * deckX / d, waypoint.Y - 20 * deckY / d, origin.Z),
                    now,
                    route.Bot,
                    false,
                    true
                )
            )
                return;
        }
        if (
            !route.Finished
            && route.LiftTarget == index
            && route.Traversal[index].Movement == "walk"
            && TraversalRecovery.CarryOverLift(
                now - route.LiftHitAt,
                origin.Z - route.LiftBaseZ,
                waypoint.X - origin.X,
                waypoint.Y - origin.Y,
                waypoint.Z - origin.Z,
                (pawn.Flags & 1) != 0
            )
        )
        {
            cornerInputs[pawn.Handle] = new(route.Bot, waypoint, now);
            if (now - route.LastLiftNote >= 3)
            {
                route.LastLiftNote = now;
                Console.WriteLine(
                    $"[ZRNavigation] LIFT FORWARD bot={route.Bot.PlayerName}; point={index + 1}; rise={origin.Z - route.LiftBaseZ:F0}"
                );
            }
            return;
        }
        // Native navigation can turn back from a drop between floor probes.
        // Keep the original input only until the next probe or liftoff.
        const float dropInterval = .45f;
        bool keepDrop =
            continuing && previous is { VerifiedDrop: true } && now - previous.Sampled < dropInterval;
        int from = route.Cursor.LastReached;
        if (
            !route.Finished
            && from >= 0
            && !route.SlowWalking
            && (pawn.Flags & 1) != 0
            && (keepDrop || now - route.LastDropProbe >= dropInterval)
            && route.Graph.Next[from].Contains(index)
            && TraversalRecovery.WalkOff(
                route.Traversal[from],
                route.Traversal[index],
                origin.X,
                origin.Y,
                origin.Z
            )
        )
        {
            if (keepDrop)
            {
                cornerInputs[pawn.Handle] = previous!;
                return;
            }
            route.LastDropProbe = now;
            var lip = RouteTerrain.Ahead(origin.X, origin.Y, waypoint.X, waypoint.Y, 96);
            var level = new Vector(lip.X, lip.Y, origin.Z + 4);
            var dropFloor = Trace.TraceHullShape(
                level,
                new Vector(lip.X, lip.Y, waypoint.Z - 22),
                new Vector(-16, -16, 0),
                new Vector(16, 16, 72),
                pawn,
                ladderGeometry
            );
            if (
                dropFloor.DidHit()
                && !dropFloor.IsAllSolid
                && dropFloor.Normal.Z >= .65f
                && Math.Abs(dropFloor.EndPos.Z - waypoint.Z) <= 22
            )
            {
                var across = Trace.TraceHullShape(
                    new Vector(origin.X, origin.Y, origin.Z + 4),
                    level,
                    new Vector(-16, -16, 0),
                    new Vector(16, 16, 72),
                    pawn,
                    ladderGeometry
                );
                if (!across.DidHit() && !across.IsAllSolid)
                {
                    cornerInputs[pawn.Handle] = new(route.Bot, waypoint, now, VerifiedDrop: true);
                    Console.WriteLine(
                        $"[ZRNavigation] WALK DROP bot={route.Bot.PlayerName}; point={index + 1}; height={origin.Z - dropFloor.EndPos.Z:F1}"
                    );
                    return;
                }
            }
        }
        if (
            !route.Finished
            && from >= 0
            && !route.SlowWalking
            && !stalled
            && (pawn.Flags & 1) != 0
            && pawn.WaterLevel <= .4f
            && RouteTerrain.OnRise(route.Graph, from, index, origin.Z)
            && ClearLandingPath(pawn, origin, waypoint, ramp: true)
        )
        {
            cornerInputs[pawn.Handle] = new(route.Bot, waypoint, now, 12, true);
            cornerNotes[pawn.Handle] = "supported uphill walk";
            return;
        }
        // Long straight walk edges can exceed the direct steering horizon.
        // Validate a short stretch of actual floor, preserving the original target.
        if (
            !route.Finished
            && from >= 0
            && !route.SlowWalking
            && (pawn.Flags & 1) != 0
            && route.Graph.Next[from].Contains(index)
            && TraversalRecovery.LongLane(
                route.Traversal[from],
                route.Traversal[index],
                origin.X,
                origin.Y,
                origin.Z,
                Config.WaypointRadius
            )
        )
        {
            var path = RouteTerrain.Ahead(origin.X, origin.Y, waypoint.X, waypoint.Y, 160);
            if (
                TrySupportedApproach(
                    pawn,
                    origin,
                    new Vector(path.X, path.Y, origin.Z),
                    now,
                    route.Bot,
                    terminal: false,
                    corridor: true,
                    directWalk: true
                )
            )
            {
                cornerNotes[pawn.Handle] = "long walk segment";
                return;
            }
        }
        // Own movement along supported open legs, leaving native pathfinding for
        // corners and obstructions. Do not retain direct input during a chase.
        if (
            !route.Finished
            && !route.SlowWalking
            && route.Traversal[index].Movement is ("walk" or "lock" or "try")
            && Math.Abs(waypoint.Z - origin.Z) <= (stalled ? 18 : 22)
            && TrySupportedApproach(
                pawn,
                origin,
                waypoint,
                now,
                route.Bot,
                terminal: false,
                corridor: true,
                directWalk: true
            )
        )
        {
            cornerNotes[pawn.Handle] = "direct route control";
            return;
        }
        if (!route.Finished && GuideTerrain(route, pawn, origin, waypoint, now, stalled))
            return;
        bool terminal = route.Finished || route.Graph.Next[route.Cursor.TargetIndex].Length == 0;
        if (TrySupportedApproach(pawn, origin, waypoint, now, route.Bot, terminal) || route.Finished)
            return;
        if (!route.Graph.TightCorners[route.Cursor.TargetIndex] && !stalled && !continuing)
        {
            cornerNotes[pawn.Handle] =
                "native navigation first: waiting for two seconds within a 24-unit area";
            return;
        }
        var goal = route.Points[route.Cursor.TargetIndex];
        float dx = goal.X - origin.X,
            dy = goal.Y - origin.Y,
            distance = MathF.Sqrt(dx * dx + dy * dy);
        if (distance < 8 || distance > 256 || Math.Abs(goal.Z - origin.Z) > 24)
        {
            cornerNotes[pawn.Handle] =
                $"distance/height: distance={distance:F1}; delta_z={goal.Z - origin.Z:F1}";
            return;
        }
        var sight = Trace.TraceEndShape(
            new Vector(origin.X, origin.Y, origin.Z + pawn.ViewOffset.Z),
            new Vector(goal.X, goal.Y, goal.Z + 36),
            pawn,
            jumpCollision
        );
        if (sight.DidHit() || sight.IsAllSolid)
        {
            cornerNotes[pawn.Handle] = "target is not directly visible";
            return;
        }
        // Ignore only the walkable step-height at the feet; the upper body must have a clear corridor.
        var body = Trace.TraceHullShape(
            new Vector(origin.X, origin.Y, origin.Z + 18),
            new Vector(goal.X, goal.Y, goal.Z + 18),
            new Vector(-16, -16, 0),
            new Vector(16, 16, 54),
            pawn,
            jumpCollision
        );
        if (body.DidHit() || body.IsAllSolid)
        {
            var e = body.HitEntity();
            cornerNotes[pawn.Handle] =
                $"body blocked: entity={(e.IsValid ? e.DesignerName : "world/none")}; hit={body.EndPos}; solid={body.IsAllSolid}";
            return;
        }
        int samples = Math.Max(1, (int)MathF.Ceiling(distance / 32));
        float floor = origin.Z;
        for (int i = 1; i <= samples; i++)
        {
            float f = (float)i / samples,
                x = origin.X + dx * f,
                y = origin.Y + dy * f;
            // A foot-sized support hull bridges tiny seams just as a player's collision hull does.
            var support = Trace.TraceHullShape(
                new Vector(x, y, floor + 18),
                new Vector(x, y, floor - 18),
                new Vector(-16, -16, 0),
                new Vector(16, 16, 2),
                pawn,
                jumpCollision
            );
            var entity = support.HitEntity();
            if (
                !support.DidHit()
                || support.IsAllSolid
                || support.Normal.Z < .65f
                || Math.Abs(support.EndPos.Z - floor) > 18
                || entity.IsValid && entity.DesignerName == "player"
            )
            {
                cornerNotes[pawn.Handle] =
                    $"support blocked: sample={i}/{samples}; xy={x:F1},{y:F1}; hit={support.DidHit()}; solid={support.IsAllSolid}; normal={support.Normal.Z:F2}; floor={floor:F1}; end={support.EndPos}; entity={(entity.IsValid ? entity.DesignerName : "world/none")}";
                return;
            }
            floor = support.EndPos.Z;
        }
        if (Math.Abs(floor - goal.Z) > 18)
        {
            cornerNotes[pawn.Handle] = $"endpoint floor mismatch: {floor:F1} vs goal {goal.Z:F1}";
            return;
        }
        cornerNotes[pawn.Handle] = "validated visible point, body clearance and floor support";
        cornerInputs[pawn.Handle] = new(route.Bot, goal, now);
    }

    private void RegisterCornerSteering()
    {
        AddCommand(
            "css_zr_corner_status",
            "Server console: inspect corner corridor support and target",
            (p, c) =>
            {
                if (p != null)
                    return;
                foreach (var route in automaticRoutes.Values)
                    if (route.Bot.IsValid && route.Bot.PlayerPawn.Value is { IsValid: true } pawn)
                        c.ReplyToCommand(
                            $"[ZRNavigation] corner_bot={route.Bot.PlayerName}; point={route.Cursor.TargetIndex + 1}; tight={route.Graph.TightCorners[route.Cursor.TargetIndex]}; position={pawn.AbsOrigin}; goal={route.Points[route.Cursor.TargetIndex]}; note={cornerNotes.GetValueOrDefault(pawn.Handle, "not sampled")}"
                        );
            }
        );
        RegisterListener<Listeners.OnMapEnd>(() =>
        {
            cornerInputs.Clear();
            cornerNotes.Clear();
        });
    }

    private void ApplyCornerInput()
    {
        DriveHills();
        foreach (var pair in cornerInputs.ToArray())
        {
            var input = pair.Value;
            if (
                !input.Bot.IsValid
                || input.Bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
                || pawn.Handle != pair.Key
                || Server.CurrentTime - input.Sampled > .6f
                || automaticMapEnding
            )
            {
                cornerInputs.Remove(pair.Key);
                continue;
            }
            if (
                pawn.Bot is not { } bot
                || pawn.MovementServices is not { } move
                || pawn.AbsOrigin is not { } origin
                || jumpSequences.ContainsKey(pawn.Handle)
                || breakableInputs.ContainsKey(pawn.Handle)
            )
                continue;
            // Native navigation can jump off a clear platform to chase a
            // different path. Explicit takeoffs already own their input above.
            if (input.DirectWalk)
            {
                bot.ButtonFlags &= ~JumpMask;
                move.QueuedButtonDownMask &= ~JumpMask;
                move.QueuedButtonChangeMask |= JumpMask;
            }
            float dx = input.Goal.X - origin.X,
                dy = input.Goal.Y - origin.Y;
            if (dx * dx + dy * dy <= input.StopRadius * input.StopRadius)
            {
                bot.ForwardSpeed = bot.LeftSpeed = 0;
                move.CmdForwardMove = move.CmdLeftMove = 0;
                bot.ButtonFlags &= ~MoveMask;
                move.QueuedButtonDownMask &= ~MoveMask;
                move.QueuedButtonChangeMask |= MoveMask;
                continue;
            }
            float desired = MathF.Atan2(dy, dx) * 180 / MathF.PI;
            // A sharp turn can leave enough sideways momentum to carry
            // the bot off the supported path before the next sample.
            if (input.DirectWalk && (pawn.Flags & 1) != 0)
            {
                var velocity = pawn.AbsVelocity;
                if (RouteTerrain.SteerAgainstDrift(dx, dy, velocity.X, velocity.Y) is { } aim)
                    (dx, dy) = aim;
            }
            // Look along the route, not at every correction to sideways speed.
            if (
                !automaticRoutes.TryGetValue(pawn.Handle, out var route)
                && !followers.ContainsKey(input.Bot.PlayerPawn.Raw)
            )
                continue;
            float now = Server.CurrentTime;
            float elapsed = route == null ? Server.TickInterval : now - route.LastViewAt;
            var previous = route?.View ?? new TravelView(pawn.EyeAngles.Y, pawn.EyeAngles.X, 0, 0);
            if (elapsed > .1f)
            {
                previous = new(pawn.EyeAngles.Y, pawn.EyeAngles.X, 0, 0);
                elapsed = Server.TickInterval;
            }
            float travel = MathF.Atan2(dy, dx) * 180 / MathF.PI;
            var view = TravelView.Step(previous.Yaw, previous.Pitch, desired, travel, elapsed);
            if (route != null)
            {
                route.View = view;
                route.LastViewAt = now;
            }
            bot.LookYaw = pawn.EyeAngles.Y = pawn.V_angle.Y = view.Yaw;
            bot.LookPitch = pawn.EyeAngles.X = pawn.V_angle.X = view.Pitch;
            bot.InhibitLookAroundTimestamp = now + 1;
            bot.LookAtSpot.X = input.Goal.X;
            bot.LookAtSpot.Y = input.Goal.Y;
            bot.LookAtSpot.Z = origin.Z + pawn.ViewOffset.Z;
            bot.LookAtSpotTimestamp = now;
            bot.LookAtSpotDuration = .4f;
            bot.IsRunning = !slowOwned.ContainsKey(pawn.Handle);
            bot.ForwardSpeed = Config.ForwardSpeed * view.Forward;
            bot.LeftSpeed = Config.ForwardSpeed * view.Left;
            move.CmdForwardMove = view.Forward;
            move.CmdLeftMove = view.Left;
            bot.ButtonFlags = (bot.ButtonFlags & ~MoveMask) | view.Buttons;
            move.QueuedButtonDownMask = (move.QueuedButtonDownMask & ~MoveMask) | view.Buttons;
            move.QueuedButtonChangeMask |= MoveMask;
        }
    }
}
