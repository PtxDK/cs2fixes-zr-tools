using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private sealed record CrouchInput(
        CCSPlayerController Bot,
        Vector? Goal,
        float Sampled,
        (float X, float Y)? Lane = null
    );

    private readonly Dictionary<nint, CrouchInput> crouchInputs = new();

    private void ClearCrouch(CCSPlayerPawn pawn)
    {
        if (!crouchInputs.Remove(pawn.Handle))
            return;
        if (pawn.Bot is { } bot && pawn.MovementServices is { } move)
        {
            bot.IsCrouching = false;
            bot.ButtonFlags &= ~DuckMask;
            move.QueuedButtonDownMask &= ~DuckMask;
            move.QueuedButtonChangeMask |= DuckMask;
        }
    }

    private void ClearCrouches()
    {
        foreach (var pair in crouchInputs.ToArray())
            if (
                pair.Value.Bot.IsValid
                && pair.Value.Bot.PlayerPawn.Value is { IsValid: true } pawn
                && pawn.Handle == pair.Key
            )
                ClearCrouch(pawn);
        crouchInputs.Clear();
    }

    private bool TryCrawlLeg(CCSPlayerPawn pawn, Vector from, Vector requested, out Vector fitted)
    {
        fitted = requested;
        float dx = requested.X - from.X,
            dy = requested.Y - from.Y,
            length = MathF.Sqrt(dx * dx + dy * dy);
        if (length > 256)
            return false;
        var ground = Trace.TraceHullShape(
            new Vector(requested.X, requested.Y, requested.Z + 8),
            new Vector(requested.X, requested.Y, requested.Z - 18),
            new Vector(-4, -4, 0),
            new Vector(4, 4, 2),
            pawn,
            ladderGeometry
        );
        if (
            !ground.DidHit()
            || ground.IsAllSolid
            || ground.Normal.Z < .5f
            || Math.Abs(ground.EndPos.Z - requested.Z) > 18
        )
            return false;
        fitted = new Vector(requested.X, requested.Y, ground.EndPos.Z);
        // A grazing side or ceiling contact can reject a passable vent.
        // Leave a small tolerance for steering. Physics still owns collision.
        var body = Trace.TraceHullShape(
            from,
            fitted,
            new Vector(-15, -15, 5),
            new Vector(15, 15, 53),
            pawn,
            ladderGeometry
        );
        if (body.DidHit() || body.IsAllSolid)
            return false;
        int count = Math.Max(1, (int)MathF.Ceiling(length / 32));
        float floor = from.Z;
        for (int i = 1; i <= count; i++)
        {
            float f = (float)i / count,
                x = from.X + dx * f,
                y = from.Y + dy * f;
            var support = Trace.TraceHullShape(
                new Vector(x, y, floor + 18),
                new Vector(x, y, floor - 18),
                new Vector(-8, -8, 0),
                new Vector(8, 8, 2),
                pawn,
                ladderGeometry
            );
            if (
                !support.DidHit()
                || support.IsAllSolid
                || support.Normal.Z < .5f
                || Math.Abs(support.EndPos.Z - floor) > 18
            )
                return false;
            floor = support.EndPos.Z;
        }
        return Math.Abs(floor - fitted.Z) <= 18;
    }

    // Run on the existing route sample. Never override a live jump, a ladder exit or a crawl under a roof.
    private bool UpdateBoxRetry(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        if (
            pawn.AbsOrigin is not { } origin
            || route.LadderActive
            || route.LadderExiting
            || route.DropColumn != null
            || route.Pursuing
            || route.Finished
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || (pawn.Flags & 33) != 1
            || pawn.WaterLevel > .4f
            || jumpSequences.ContainsKey(pawn.Handle)
            || breakableInputs.ContainsKey(pawn.Handle)
        )
        {
            route.BoxRunUp = null;
            return false;
        }
        int target = route.Cursor.TargetIndex,
            from = route.Cursor.LastReached;
        if (route.BoxRunUp != null && (target != route.BoxTakeoff || now >= route.BoxRetryUntil))
            route.BoxRunUp = null;
        int landing = target;
        if (from >= 0 && RouteCrouch.IsBoxLanding(route.Graph, from) && route.Graph.Next[from][0] == target)
        {
            landing = from;
            from = route.Graph.Previous[landing][0];
        }
        bool missed =
            now >= route.NextBoxRetry
            && from >= 0
            && route.Graph.Next[from].Length == 1
            && route.Graph.Next[from][0] == landing
            && (
                route.Traversal[landing].Movement == "crouch"
                || RouteCrouch.IsBoxLanding(route.Graph, landing)
            )
            && RouteCrouch.MissedBox(
                route.Traversal[from],
                route.Traversal[landing],
                origin.X,
                origin.Y,
                origin.Z
            );
        if (!missed && route.BoxRunUp == null)
            return false;
        var stand = Trace.TraceHullShape(
            origin,
            origin,
            new Vector(-16, -16, 3),
            new Vector(16, 16, 72),
            pawn,
            ladderGeometry
        );
        if (stand.IsAllSolid || stand.DidHit())
        {
            route.BoxRunUp = null;
            return false;
        }
        if (missed)
        {
            var start = route.Points[from];
            var end = route.Points[landing];
            if (
                RouteJump.Direction(end.X - start.X, end.Y - start.Y) is not { } dir
                || !route.Cursor.RecoverAt(from)
            )
                return false;
            route.BoxTakeoff = from;
            route.BoxRetryUntil = now + 1.6f;
            route.NextBoxRetry = now + 3;
            route.BoxRunUp = new Vector(start.X - 56 * dir.X, start.Y - 56 * dir.Y, start.Z);
            route.FailedApproachGoal = null;
            route.CrawlAlignmentGoal = null;
            route.LastIssue = -100;
            pendingTakeoffs.Remove(pawn.Handle);
            cornerInputs.Remove(pawn.Handle);
            Console.WriteLine(
                $"[ZRCrouch] STAND RETRY bot={route.Bot.PlayerName}; takeoff={from + 1}; landing={target + 1}; position={origin}"
            );
        }
        crouchInputs.Remove(pawn.Handle);
        if (pawn.Bot is { } bot && pawn.MovementServices is { } move)
        {
            bot.IsCrouching = false;
            bot.ButtonFlags &= ~DuckMask;
            move.QueuedButtonDownMask &= ~DuckMask;
            move.QueuedButtonChangeMask |= DuckMask;
        }
        if (
            route.BoxRunUp is { } goal
            && TrySupportedApproach(pawn, origin, goal, now, route.Bot, false, true)
        )
            return true;
        route.BoxRunUp = null;
        return false;
    }

    private void UpdateCrouchRoute(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        if (pawn.AbsOrigin is not { } origin)
            return;
        // Jump pulses exclusively own duck until landing/timeout.
        if (jumpSequences.ContainsKey(pawn.Handle))
        {
            crouchInputs.Remove(pawn.Handle);
            return;
        }
        if (route.FailedApproachGoal is { } retreat)
        {
            if (
                route.Cursor.TargetIndex != route.FailedApproachPoint
                || Math.Pow(retreat.X - origin.X, 2) + Math.Pow(retreat.Y - origin.Y, 2) <= 16 * 16
            )
            {
                route.FailedApproachGoal = null;
            }
            else if (TryCrawlLeg(pawn, origin, retreat, out var checkedRetreat))
            {
                // Retreat through the same narrow opening used on the way in.
                crouchInputs[pawn.Handle] = CrawlOpening(route, pawn, origin, checkedRetreat, now)
                    ?? new(route.Bot, checkedRetreat, now);
                return;
            }
            else
                route.FailedApproachGoal = null;
        }
        if (route.CrawlAlignmentTarget != route.Cursor.TargetIndex)
        {
            route.CrawlAlignmentTarget = route.Cursor.TargetIndex;
            route.CrawlAlignmentGoal = null;
            route.CrawlAlignmentWatch.Reset();
            route.CrawlSideAttempt = route.Bot.Slot;
        }
        var destination = route.Points[route.Cursor.TargetIndex];
        bool required = RouteCrouch.Required(route.Graph, route.Cursor);
        bool canRetry =
            required
            && !route.Finished
            && !route.LadderActive
            && route.DropColumn == null
            && !route.Pursuing
            && !attackPointRuns.ContainsKey(pawn.Handle)
            && !swimmingInputs.ContainsKey(pawn.Handle)
            && pawn.MoveType == MoveType_t.MOVETYPE_WALK
            && (pawn.Flags & 33) == 1;
        // A crouch landing can lead straight to a running jump on the same
        // platform. Require full standing clearance up to the takeoff before
        // releasing duck. Stay crouched under pipes and when leaving a ladder.
        if (
            canRetry
            && !route.LadderExiting
            && route.Cursor.LastReached >= 0
            && RouteCrouch.StandForTakeoff(
                route.Traversal[route.Cursor.LastReached],
                route.Traversal[route.Cursor.TargetIndex],
                origin.X,
                origin.Y,
                origin.Z
            )
        )
        {
            var head = Trace.TraceHullShape(
                new Vector(origin.X, origin.Y, origin.Z + 52),
                new Vector(destination.X, destination.Y, origin.Z + 52),
                new Vector(-16, -16, 0),
                new Vector(16, 16, 20),
                pawn,
                ladderGeometry
            );
            if (!head.DidHit() && !head.IsAllSolid)
            {
                ClearCrouch(pawn);
                route.CrawlAlignmentGoal = null;
                route.FailedApproach.Observe(now, false, origin.X, origin.Y, origin.Z);
                return;
            }
        }
        if (route.FailedApproach.Observe(now, canRetry, origin.X, origin.Y, origin.Z))
        {
            foreach (
                int point in TraversalRecovery.RetryApproaches(
                    route.Graph,
                    route.Cursor,
                    origin.X,
                    origin.Y,
                    origin.Z
                )
            )
            {
                if (
                    !TryCrawlLeg(pawn, origin, route.Points[point], out var approach)
                    || !route.Cursor.RecoverAt(point)
                )
                    continue;
                ClearCrouch(pawn);
                cornerInputs.Remove(pawn.Handle);
                route.CrawlAlignmentGoal = null;
                route.FailedApproachGoal = approach;
                route.FailedApproachPoint = point;
                route.LastIssue = -100;
                route.LastProgress = now;
                crouchInputs[pawn.Handle] = new(route.Bot, approach, now);
                Console.WriteLine(
                    $"[ZRCrouch] RETRY BACKOFF bot={route.Bot.PlayerName}; approach={point + 1}; goal={approach}; stalled_seconds=6; backward_limit={GraphCursor.BackwardPointLimit}"
                );
                return;
            }
        }
        if (
            required
            && !route.LadderActive
            && destination.Z - origin.Z > 18
            && pawn.MoveType == MoveType_t.MOVETYPE_WALK
            && (pawn.Flags & 33) == 1
        )
        {
            // The ZR pack overlaps when collision is disabled. A teammate's hull
            // cannot make a standing takeoff impossible. Ignore feet touching the floor.
            var stand = Trace.TraceHullShape(
                origin,
                origin,
                new Vector(-16, -16, 3),
                new Vector(16, 16, 72),
                pawn,
                ladderGeometry
            );
            if ((stand.DidHit() || stand.IsAllSolid) && now - route.LastStandNote >= 6)
            {
                route.LastStandNote = now;
                Console.WriteLine(
                    $"[ZRCrouch] LOW TAKEOFF bot={route.Bot.PlayerName}; point={route.Cursor.TargetIndex + 1}; position={origin}; rise={destination.Z - origin.Z:F1}"
                );
            }
            if (!stand.DidHit() && !stand.IsAllSolid)
            {
                ClearCrouch(pawn);
                if (!RouteJump.RaisedCrouch(destination.Z - origin.Z))
                {
                    // A fall can leave the destination above jump height. Recover a connected low approach, never jump straight at the top.
                    var queue = new Queue<(int Point, int Depth)>();
                    var seen = new HashSet<int>();
                    queue.Enqueue((route.Cursor.TargetIndex, 0));
                    int approach = -1;
                    double best = double.MaxValue;
                    while (queue.Count > 0)
                    {
                        var item = queue.Dequeue();
                        if (!seen.Add(item.Point))
                            continue;
                        var point = route.Points[item.Point];
                        double distance = Math.Pow(point.X - origin.X, 2) + Math.Pow(point.Y - origin.Y, 2);
                        if (
                            item.Depth > 0
                            && route.Cursor.CanRejoin(item.Point)
                            && Math.Abs(point.Z - origin.Z) <= 24
                            && distance <= 256 * 256
                            && route.Traversal[item.Point].Movement is "walk" or "slow" or "jump"
                            && distance < best
                        )
                        {
                            approach = item.Point;
                            best = distance;
                        }
                        if (item.Depth < GraphCursor.BackwardPointLimit)
                            foreach (int previous in route.Graph.Previous[item.Point])
                                queue.Enqueue((previous, item.Depth + 1));
                    }
                    if (approach >= 0 && route.Cursor.RecoverAt(approach))
                    {
                        route.LastIssue = -100;
                        route.LastProgress = now;
                        Console.WriteLine(
                            $"[ZRCrouch] RECOVER LOW APPROACH bot={route.Bot.PlayerName}; point={approach + 1}; position={origin}"
                        );
                    }
                    return;
                }
                float dx = destination.X - origin.X,
                    dy = destination.Y - origin.Y;
                if (dx * dx + dy * dy <= 96 * 96 && RouteJump.Direction(dx, dy) is { } direction)
                {
                    if (!recoveryMemory.TryGetValue(pawn.Handle, out var memory))
                    {
                        memory = new()
                        {
                            X = origin.X,
                            Y = origin.Y,
                            Since = now,
                        };
                        recoveryMemory[pawn.Handle] = memory;
                    }
                    if (
                        now - memory.LastAttempt >= 2
                        && StartJumpPulse(route.Bot, true, direction.X, direction.Y, planned: true)
                    )
                    {
                        memory.LastAttempt = now;
                        Console.WriteLine(
                            $"[ZRJumpRecovery] BOX APPROACH bot={route.Bot.PlayerName}; target={route.Cursor.TargetIndex + 1}; rise={destination.Z - origin.Z:F1}"
                        );
                    }
                }
                return;
            }
        }
        // Once off a crouched platform, do not carry that platform's duck requirement onto the floor.
        if (
            required
            && route.Traversal[route.Cursor.TargetIndex].Movement != "crouch"
            && route.Cursor.LastReached >= 0
            && RouteCrouch.DroppedBelow(route.Points[route.Cursor.LastReached].Z, origin.Z)
        )
        {
            var roof = Trace.TraceHullShape(
                origin,
                origin,
                new Vector(-16, -16, 3),
                new Vector(16, 16, 72),
                pawn,
                ladderGeometry
            );
            if (!roof.DidHit() && !roof.IsAllSolid)
            {
                ClearCrouch(pawn);
                return;
            }
        }
        if (!required && crouchInputs.ContainsKey(pawn.Handle))
        {
            var stand = Trace.TraceHullShape(
                origin,
                origin,
                new Vector(-16, -16, 3),
                new Vector(16, 16, 72),
                pawn,
                ladderGeometry
            );
            required = stand.DidHit() || stand.IsAllSolid;
        }
        if (!required)
        {
            ClearCrouch(pawn);
            return;
        }
        Vector? goal = null;
        var target = route.Points[route.Cursor.TargetIndex];
        if (
            !route.Finished
            && !route.LadderActive
            && pawn.MoveType == MoveType_t.MOVETYPE_WALK
            && Math.Pow(target.X - origin.X, 2) + Math.Pow(target.Y - origin.Y, 2) <= 256 * 256
            && Math.Abs(target.Z - origin.Z) <= 32
        )
        {
            bool stalled = route.CrawlAlignmentWatch.Observe(
                now,
                route.Cursor.TargetIndex,
                origin.X,
                origin.Y,
                origin.Z
            );
            bool local =
                canRetry
                && route.Traversal[route.Cursor.TargetIndex].Movement == "crouch"
                && Math.Abs(target.Z - origin.Z) <= 18
                && !route.LadderExiting
                && !route.WaitingAtPoint
                && route.Cursor.LastReached >= 0
                && route.Traversal[route.Cursor.LastReached].Movement != "ladder";
            if (local && CrawlOpening(route, pawn, origin, target, now) is { } gap)
            {
                crouchInputs[pawn.Handle] = gap;
                return;
            }
            if (
                now < route.CrawlAlignUntil
                && route.CrawlAlignmentGoal is { } cached
                && Math.Pow(cached.X - origin.X, 2) + Math.Pow(cached.Y - origin.Y, 2) > 12 * 12
                && TryCrawlLeg(pawn, origin, cached, out var checkedGoal)
            )
                goal = checkedGoal;
            else if (TryCrawlLeg(pawn, origin, target, out var fitted) && !(local && stalled))
            {
                goal = fitted;
                route.CrawlAlignmentGoal = null;
            }
            else
            {
                if (stalled && now - route.LastCrawlAlignmentProbe >= .75f)
                {
                    route.CrawlAlignmentGoal = null;
                    route.LastCrawlAlignmentProbe = now;
                    float best = float.MaxValue;
                    foreach (
                        var offset in TraversalRecovery.CrawlOffsets(target.X - origin.X, target.Y - origin.Y)
                    )
                    {
                        var candidate = new Vector(origin.X + offset.X, origin.Y + offset.Y, origin.Z);
                        if (
                            !TryCrawlLeg(pawn, origin, candidate, out var aligned)
                            || !TryCrawlLeg(pawn, aligned, target, out _)
                        )
                            continue;
                        float score =
                            offset.X * offset.X
                            + offset.Y * offset.Y
                            + MathF.Pow(target.X - aligned.X, 2)
                            + MathF.Pow(target.Y - aligned.Y, 2);
                        if (score < best)
                        {
                            best = score;
                            goal = aligned;
                        }
                    }
                    // If the opening is around a lip, validate just the first short leg.
                    // Re-evaluate the rest from there rather than demanding one straight corridor.
                    if (goal == null && local)
                    {
                        foreach (
                            var step in TraversalRecovery.LocalCrawlSteps(
                                target.X - origin.X,
                                target.Y - origin.Y,
                                route.CrawlSideAttempt++
                            )
                        )
                        {
                            var candidate = new Vector(origin.X + step.X, origin.Y + step.Y, origin.Z);
                            if (!TryCrawlLeg(pawn, origin, candidate, out var aligned))
                                continue;
                            goal = aligned;
                            break;
                        }
                    }
                    route.CrawlAlignUntil = now + .75f;
                    route.CrawlAlignmentGoal = goal;
                    if (goal != null)
                        Console.WriteLine(
                            $"[ZRCrouch] ALIGN bot={route.Bot.PlayerName}; point={route.Cursor.TargetIndex + 1}; goal={goal}; position={origin}"
                        );
                }
            }
        }
        if (goal == null && canRetry && !route.LadderExiting)
            goal = ShortCrawlGoal(pawn, origin, target);
        // Follow the horizontal exit across the platform first; a diagonal trace to the lower floor hits the box itself.
        if (
            goal == null
            && !route.Finished
            && !route.LadderActive
            && pawn.MoveType == MoveType_t.MOVETYPE_WALK
            && RouteCrouch.LocalDrop(target.Z - origin.Z)
        )
        {
            float dx = target.X - origin.X,
                dy = target.Y - origin.Y,
                length = MathF.Sqrt(dx * dx + dy * dy);
            // Carry momentum beyond a drop lip when the lower marker is inside the braking radius.
            var exits = route.Graph.Next[route.Cursor.TargetIndex];
            if (length <= 14 && exits.Length == 1 && !jumpSequences.ContainsKey(pawn.Handle))
            {
                var next = route.Points[exits[0]];
                float ax = next.X - target.X,
                    ay = next.Y - target.Y,
                    span = MathF.Sqrt(ax * ax + ay * ay);
                if (span >= 24 && span <= 192 && route.Traversal[exits[0]].Movement is "walk" or "crouch")
                {
                    var carry = new Vector(target.X + ax / span * 22, target.Y + ay / span * 22, origin.Z);
                    var path = Trace.TraceHullShape(
                        origin,
                        carry,
                        new Vector(-16, -16, 4),
                        new Vector(16, 16, 54),
                        pawn,
                        ladderGeometry
                    );
                    var floor = Trace.TraceHullShape(
                        new Vector(target.X, target.Y, origin.Z + 2),
                        new Vector(target.X, target.Y, target.Z - 12),
                        new Vector(-3, -3, 0),
                        new Vector(3, 3, 2),
                        pawn,
                        ladderGeometry
                    );
                    if (
                        !path.DidHit()
                        && !path.IsAllSolid
                        && floor.DidHit()
                        && !floor.IsAllSolid
                        && floor.Normal.Z >= .5f
                        && Math.Abs(floor.EndPos.Z - target.Z) <= 12
                    )
                        goal = carry;
                }
            }
            if (goal == null && length >= 1 && length <= 192)
            {
                float step = Math.Min(length, 24);
                var ahead = new Vector(
                    origin.X + dx / length * step,
                    origin.Y + dy / length * step,
                    origin.Z
                );
                var corridor = Trace.TraceHullShape(
                    origin,
                    ahead,
                    new Vector(-16, -16, 4),
                    new Vector(16, 16, 54),
                    pawn,
                    ladderGeometry
                );
                var support = Trace.TraceHullShape(
                    new Vector(ahead.X, ahead.Y, origin.Z + 2),
                    new Vector(ahead.X, ahead.Y, origin.Z - 96),
                    new Vector(-4, -4, 0),
                    new Vector(4, 4, 2),
                    pawn,
                    ladderGeometry
                );
                if (
                    !corridor.DidHit()
                    && !corridor.IsAllSolid
                    && support.DidHit()
                    && !support.IsAllSolid
                    && support.Normal.Z >= .5f
                )
                    goal = ahead;
            }
        }
        crouchInputs[pawn.Handle] = new(route.Bot, goal, now);
    }

    private void RegisterCrouchGuidance()
    {
        AddCommand("css_zr_crouch_status", "Server console crouch movement diagnostics", (p, c) =>
        {
            if (p != null)
                return;
            foreach (var route in automaticRoutes.Values)
            {
                var pawn = route.Bot.PlayerPawn.Value;
                if (pawn is not { IsValid: true } || pawn.AbsOrigin is not { } origin)
                    continue;
                crouchInputs.TryGetValue(pawn.Handle, out var input);
                var target = route.Points[route.Cursor.TargetIndex];
                c.ReplyToCommand(
                    $"[ZRCrouch] bot={route.Bot.PlayerName}; point={route.Cursor.TargetIndex + 1}; movement={route.Traversal[route.Cursor.TargetIndex].Movement}; target={target}; position={origin}; goal={input?.Goal}; lane={input?.Lane}; active={input != null}; jumping={jumpSequences.ContainsKey(pawn.Handle)}; saved_points={route.Points.Length}"
                );
            }
        });
        RegisterListener<Listeners.OnMapEnd>(ClearCrouches);
    }

    private void ApplyCrouchInput()
    {
        foreach (var pair in crouchInputs.ToArray())
        {
            var input = pair.Value;
            if (
                !input.Bot.IsValid
                || input.Bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
                || pawn.Handle != pair.Key
            )
            {
                crouchInputs.Remove(pair.Key);
                continue;
            }
            if (Server.CurrentTime - input.Sampled > 1 || automaticMapEnding)
            {
                ClearCrouch(pawn);
                continue;
            }
            if (pawn.Bot is not { } bot || pawn.MovementServices is not { } move)
                continue;
            if (jumpSequences.ContainsKey(pawn.Handle))
                continue;
            bot.IsCrouching = true;
            bot.ButtonFlags |= DuckMask;
            move.QueuedButtonDownMask |= DuckMask;
            move.QueuedButtonChangeMask |= DuckMask;
            if (
                input.Goal is not { } goal
                || pawn.AbsOrigin is not { } origin
                || jumpSequences.ContainsKey(pawn.Handle)
                || breakableInputs.ContainsKey(pawn.Handle)
                || swimmingInputs.ContainsKey(pawn.Handle)
                || automaticRoutes.TryGetValue(pawn.Handle, out var route) && route.LadderActive
            )
                continue;
            float dx = goal.X - origin.X,
                dy = goal.Y - origin.Y;
            if (input.Lane is { } lane)
            {
                var velocity = pawn.AbsVelocity;
                (dx, dy) = RouteCrouch.Align(lane.X, lane.Y, dx, dy, velocity.X, velocity.Y);
            }
            else if (dx * dx + dy * dy <= 10 * 10)
            {
                bot.ForwardSpeed = bot.LeftSpeed = 0;
                move.CmdForwardMove = move.CmdLeftMove = 0;
                bot.ButtonFlags &= ~MoveMask;
                move.QueuedButtonDownMask &= ~MoveMask;
                move.QueuedButtonChangeMask |= MoveMask;
                continue;
            }
            float yaw = MathF.Atan2(dy, dx) * 180 / MathF.PI;
            bot.LookYaw = yaw;
            bot.LookPitch = 0;
            bot.InhibitLookAroundTimestamp = Server.CurrentTime + 1;
            bot.LookAtSpot.X = goal.X;
            bot.LookAtSpot.Y = goal.Y;
            bot.LookAtSpot.Z = origin.Z + pawn.ViewOffset.Z;
            bot.LookAtSpotTimestamp = Server.CurrentTime;
            bot.LookAtSpotDuration = .4f;
            pawn.EyeAngles.Y = yaw;
            pawn.V_angle.Y = yaw;
            bot.IsRunning = true;
            bot.ForwardSpeed = Config.ForwardSpeed;
            bot.LeftSpeed = 0;
            move.CmdForwardMove = 1;
            move.CmdLeftMove = 0;
            bot.ButtonFlags = (bot.ButtonFlags & ~MoveMask) | 8;
            move.QueuedButtonDownMask = (move.QueuedButtonDownMask & ~MoveMask) | 8;
            move.QueuedButtonChangeMask |= MoveMask;
        }
    }
}
