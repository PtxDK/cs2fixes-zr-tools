using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace BotNav;

public partial class BotNavPlugin
{
    private readonly Dictionary<nint, CCSPlayerController> guidedLadders = new();
    private readonly TraceOptions ladderGeometry = new()
    {
        InteractsAs = Contents.Player,
        InteractsWith = Masks.All,
        InteractsExclude = Contents.Trigger | Contents.Player | Contents.Npc,
    };
    private const ulong LadderMoveMask = 1 | 8 | 16 | 512 | 1024;

    private static void ClearLadderInput(CCSPlayerPawn pawn)
    {
        if (pawn.Bot == null || pawn.MovementServices == null)
            return;
        pawn.Bot.ForwardSpeed = pawn.Bot.LeftSpeed = 0;
        pawn.MovementServices.CmdForwardMove = pawn.MovementServices.CmdLeftMove = 0;
        pawn.Bot.ButtonFlags &= ~(LadderMoveMask | JumpMask);
        pawn.MovementServices.QueuedButtonDownMask &= ~(LadderMoveMask | JumpMask);
        pawn.MovementServices.QueuedButtonChangeMask |= LadderMoveMask | JumpMask;
        pawn.Bot.LookAtSpotDuration = 0;
        pawn.Bot.InhibitLookAroundTimestamp = Server.CurrentTime;
    }

    private void ClearLadderGuidance()
    {
        foreach (var pair in guidedLadders)
            if (
                pair.Value.IsValid
                && pair.Value.PlayerPawn.Value is { IsValid: true } p
                && p.Handle == pair.Key
            )
                ClearLadderInput(p);
        guidedLadders.Clear();
    }

    // Probe on the route sample, never inside the high-frequency input writer.
    private void ProbeClimbClearance(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        route.LipIndex = -1;
        route.OverheadAttackUntil = 0;
        if (
            !route.LadderActive
            || route.LadderDirection <= 0
            || route.LadderExiting
            || route.Pursuing
            || pawn.MoveType != MoveType_t.MOVETYPE_LADDER
            || pawn.AbsOrigin is not { } origin
        )
            return;
        int i = route.Cursor.TargetIndex;
        var p = route.Traversal[i];
        if (
            now < route.LipProbeAfter
            || !LadderExitSteering.StalledBelowDeck(
                p.Movement,
                p.Z - origin.Z,
                pawn.AbsVelocity.Z,
                now - route.LadderStarted
            )
        )
            return;
        route.LipProbeAfter = now + 1;
        var mins = new Vector(-15, -15, 2);
        var maxs = new Vector(15, 15, 71);
        bool Clear(Vector a, Vector b)
        {
            var tr = Trace.TraceHullShape(a, b, mins, maxs, pawn, ladderGeometry);
            return !tr.DidHit() && !tr.IsAllSolid;
        }
        if (Clear(origin, new Vector(origin.X, origin.Y, p.Z + 3)))
            return;
        // A breakable ceiling can cover the entire ladder. Only swing at
        // a real panel immediately overhead while stalled, never at a player.
        var up = Trace.TraceEndShape(
            new Vector(origin.X, origin.Y, origin.Z + pawn.ViewOffset.Z),
            new Vector(origin.X, origin.Y, origin.Z + pawn.ViewOffset.Z + 42),
            pawn,
            jumpCollision
        );
        if (
            up.DidHit()
            && !up.IsAllSolid
            && up.HitEntity() is { IsValid: true, DesignerName: "func_breakable" } panel
            && panel.As<CBaseEntity>() is { Health: > 0, TakesDamage: true }
            && ObstacleKnifePulse.IsKnife(ActiveKnifeWeaponName(pawn))
        )
        {
            // Recheck the knife lane on the next route sample while the panel remains.
            route.LipProbeAfter = now + .25f;
            route.OverheadAttackUntil = route.LipProbeAfter;
            Console.WriteLine(
                $"[ZRNavigation] LADDER PANEL bot={route.Bot.PlayerName}; point={i + 1}; health={panel.As<CBaseEntity>().Health}"
            );
            return;
        }
        var side = LadderExitSteering.SideDirection(p.X - origin.X, p.Y - origin.Y, route.LadderYaw);
        // Only strafe along the ladder if both the side and the vertical hull fit.
        foreach (float offset in new[] { 24f, -24f, 44f, -44f, 64f, -64f })
        {
            var next = new Vector(origin.X + side.X * offset, origin.Y + side.Y * offset, origin.Z);
            if (!Clear(origin, next) || !Clear(next, new Vector(next.X, next.Y, p.Z + 3)))
                continue;
            route.LipIndex = i;
            route.LipUntil = now + .25f;
            route.LipX = next.X;
            route.LipY = next.Y;
            Console.WriteLine(
                $"[ZRNavigation] LADDER CLEARANCE bot={route.Bot.PlayerName}; point={i + 1}; side={offset:F0}"
            );
            return;
        }
    }

    private void RegisterLadderGuidance()
    {
        AddCommand("css_zr_ladder_probe_at", "Server console replay: x y z landing-point", (p, c) =>
        {
            if (p != null || c.ArgCount != 5)
                return;
            var graph = ReadAutomaticPoints();
            if (graph == null)
                return;
            var values = new float[3];
            for (int i = 0; i < 3; i++)
                if (
                    !float.TryParse(
                        c.GetArg(i + 1),
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out values[i]
                    )
                    || !float.IsFinite(values[i])
                    || Math.Abs(values[i]) > 100000
                )
                    return;
            if (!int.TryParse(c.GetArg(4), out int id) || id < 1 || id > graph.Points.Length)
                return;
            int index = id - 1;
            int prior = graph.Previous[index].FirstOrDefault(i => graph.Points[i].Movement == "ladder", -1);
            float yaw = prior >= 0 ? graph.Points[prior].LadderYaw ?? -90 : -90;
            int next = index;
            var direction = LadderExitSteering.SideDirection(
                graph.Points[index].X - values[0],
                graph.Points[index].Y - values[1],
                yaw
            );
            var target = graph.Points[index] with
            {
                X = values[0] + direction.X * 40,
                Y = values[1] + direction.Y * 40,
            };
            var pawn = Utilities.GetPlayers().FirstOrDefault(p => p.IsValid && !p.IsBot)?.PlayerPawn.Value;
            var from = new Vector(values[0], values[1], values[2]);
            var floor = Trace.TraceHullShape(
                new Vector(target.X, target.Y, target.Z + 18),
                new Vector(target.X, target.Y, target.Z - 24),
                new Vector(-8, -8, 0),
                new Vector(8, 8, 2),
                pawn,
                ladderGeometry
            );
            var end = new Vector(target.X, target.Y, values[2]);
            var trace = Trace.TraceHullShape(
                from,
                end,
                new Vector(-16, -16, 4),
                new Vector(16, 16, 54),
                pawn,
                ladderGeometry
            );
            var fit = Trace.TraceHullShape(
                end,
                end,
                new Vector(-16, -16, 4),
                new Vector(16, 16, 54),
                pawn,
                ladderGeometry
            );
            c.ReplyToCommand(
                $"[ZRLadderProbe] landing={id}; next={next + 1}; from={from}; end={end}; hit={trace.DidHit()}; solid={trace.IsAllSolid}; fraction={trace.Fraction}; normal={trace.Normal}; hit_pos={trace.EndPos}; fit_hit={fit.DidHit()}; fit_solid={fit.IsAllSolid}; floor_hit={floor.DidHit()}; floor_solid={floor.IsAllSolid}"
            );
        });
        AddCommand("css_zr_ladder_status", "Server console ladder exit clearance diagnostics", (p, c) =>
        {
            if (p != null)
                return;
            foreach (var route in automaticRoutes.Values)
            {
                var pawn = route.Bot.PlayerPawn.Value;
                if (pawn is not { IsValid: true, LifeState: 0 } || pawn.AbsOrigin is not { } origin)
                    continue;
                int index = route.Cursor.TargetIndex;
                var target = route.Points[index];
                if (
                    !route.LadderActive
                    && route.Traversal[index].Movement != "ladder"
                    && pawn.MoveType != MoveType_t.MOVETYPE_LADDER
                )
                    continue;
                bool crouch = route.Traversal[index].Movement == "crouch";
                int exitIndex = index;
                if (crouch)
                {
                    var side = LadderExitSteering.SideDirection(
                        target.X - origin.X,
                        target.Y - origin.Y,
                        route.LadderYaw
                    );
                    target = new Vector(origin.X + side.X * 40, origin.Y + side.Y * 40, target.Z);
                }
                var floor = Trace.TraceHullShape(
                    new Vector(target.X, target.Y, target.Z + 18),
                    new Vector(target.X, target.Y, target.Z - 24),
                    new Vector(-8, -8, 0),
                    new Vector(8, 8, 2),
                    pawn,
                    ladderGeometry
                );
                var end = new Vector(target.X, target.Y, crouch ? origin.Z : target.Z + 2);
                var from = new Vector(origin.X, origin.Y, origin.Z + (crouch ? 0 : 2));
                var mins = new Vector(-16, -16, crouch ? 4 : 0);
                var maxs = new Vector(16, 16, crouch ? 54 : 72);
                var occupied = Trace.TraceHullShape(from, end, mins, maxs, pawn, jumpCollision);
                var geometry = Trace.TraceHullShape(from, end, mins, maxs, pawn, ladderGeometry);
                c.ReplyToCommand(
                    $"[ZRLadder] bot={route.Bot.PlayerName}; point={index + 1}; movement={route.Traversal[index].Movement}; exit_point={exitIndex + 1}; active={route.LadderActive}; exiting={route.LadderExiting}; pos={origin}; target={end}; original_hit={occupied.DidHit()}; original_entity={(occupied.HitEntity().IsValid ? occupied.HitEntity().DesignerName : "world/none")}; geometry_hit={geometry.DidHit()}; geometry_solid={geometry.IsAllSolid}; geometry_entity={(geometry.HitEntity().IsValid ? geometry.HitEntity().DesignerName : "world/none")}; floor={floor.DidHit() && !floor.IsAllSolid}; floor_z={floor.EndPos.Z:F3}"
                );
            }
        });
        RegisterListener<Listeners.OnMapEnd>(ClearLadderGuidance);
    }

    private void ApplyLadderInput()
    {
        var active = new HashSet<nint>();
        foreach (var route in automaticRoutes.Values.ToArray())
        {
            var controller = route.Bot;
            if (
                !controller.IsValid
                || controller.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
                || pawn.Bot == null
                || pawn.MovementServices == null
                || pawn.AbsOrigin == null
                || route.Finished
                || route.WaitingAtPoint
                || route.JumpReanchorPending
                || automaticMapEnding
                || (pawn.Flags & 32) != 0
                || pawn.MoveType is not (MoveType_t.MOVETYPE_WALK or MoveType_t.MOVETYPE_LADDER)
            )
                continue;
            var origin = pawn.AbsOrigin;
            int index = route.Cursor.TargetIndex;
            if (index >= route.Traversal.Length)
                continue;
            var instruction = route.Traversal[index];
            var target = route.Points[index];
            float now = Server.CurrentTime;
            float dx = target.X - origin.X,
                dy = target.Y - origin.Y,
                horizontal = MathF.Sqrt(dx * dx + dy * dy);
            if (
                (route.DropColumn != null || route.Graph.DescendingLadders[index])
                && UpdateFastDrop(route, pawn, now)
            )
            {
                active.Add(pawn.Handle);
                guidedLadders[pawn.Handle] = controller;
                continue;
            }
            bool ladder = instruction.Movement == "ladder";
            if (
                ladder
                && pawn.MoveType != MoveType_t.MOVETYPE_LADDER
                && jumpSequences.TryGetValue(pawn.Handle, out var flight)
                && flight.BoxLanding is { Movement: "ladder" }
            )
                continue;
            int priorLadder = route
                .Graph.Previous[index]
                .FirstOrDefault(i => route.Traversal[i].Movement == "ladder", -1);
            // A bot can catch a low ladder on the short platform leading to the
            // last climb. Steer to the walk marker until it reaches the deck.
            bool crossDeck =
                instruction.Movement == "walk"
                && priorLadder < 0
                && pawn.MoveType == MoveType_t.MOVETYPE_LADDER
                && horizontal <= 144
                && Math.Abs(target.Z - origin.Z) <= 40
                && route
                    .Graph.Next[index]
                    .Any(n => route.Traversal[n].Movement == "ladder" && !route.Graph.DescendingLadders[n]);
            bool adoptExit =
                !ladder && (priorLadder >= 0 || crossDeck) && pawn.MoveType == MoveType_t.MOVETYPE_LADDER;
            int direction = route.Graph.DescendingLadders[
                ladder ? index
                : priorLadder >= 0 ? priorLadder
                : index
            ]
                ? -1
                : 1;
            float face = instruction.LadderYaw
                ?? (priorLadder >= 0 ? route.Traversal[priorLadder].LadderYaw : null)
                ?? route.LadderYaw;
            var approach = LadderApproachSteering.Calculate(dx, dy, instruction.LadderYaw ?? route.LadderYaw);

            // Probe the mount at most four times a second. Once attached, the
            // engine contact normal can correct the facing recorded by the editor.
            bool mountReady = false;
            if (
                !route.LadderActive
                && (ladder || adoptExit)
                && now >= route.LadderRetryAfter
                && horizontal <= 320
                && now - route.LastLadderMountProbe >= .25f
            )
            {
                route.LastLadderMountProbe = now;
                bool attached = pawn.MoveType == MoveType_t.MOVETYPE_LADDER;
                float? baseHeight = LadderApproachSteering.BaseHeight(route.Graph, index);
                bool rightFloor = baseHeight.HasValue
                    ? MathF.Abs(origin.Z - baseHeight.Value) <= 48
                    : target.Z - origin.Z <= 256;
                if (attached)
                    mountReady = true;
                else if (rightFloor && (pawn.Flags & 1) != 0 && approach.ForwardGap >= -12)
                {
                    // A sloping ladder marker is above and behind its walkable foot.
                    // Test the approach up to the face rather than asking for floor inside it.
                    float fraction =
                        route.Inclined[index] && ladder && direction > 0 && horizontal <= 128
                            ? Math.Max(0, 1 - 24 / Math.Max(1, horizontal))
                            : 1;
                    var corridor = Trace.TraceHullShape(
                        new Vector(origin.X, origin.Y, origin.Z),
                        new Vector(origin.X + dx * fraction, origin.Y + dy * fraction, origin.Z),
                        new Vector(-16, -16, 4),
                        new Vector(16, 16, pawn.Bot.IsCrouching ? 54 : 72),
                        pawn,
                        ladderGeometry
                    );
                    mountReady = !corridor.DidHit() && !corridor.IsAllSolid;
                    if (mountReady)
                        foreach (float part in new[] { .25f, .5f, .75f, 1f })
                        {
                            float x = origin.X + dx * part * fraction,
                                y = origin.Y + dy * part * fraction;
                            var support = Trace.TraceHullShape(
                                new Vector(x, y, origin.Z + 20),
                                new Vector(x, y, origin.Z - 32),
                                new Vector(-8, -8, 0),
                                new Vector(8, 8, 2),
                                pawn,
                                ladderGeometry
                            );
                            if (
                                !support.DidHit()
                                || support.IsAllSolid
                                || support.Normal.Z < .5f
                                || MathF.Abs(support.EndPos.Z - origin.Z) > 18
                            )
                            {
                                mountReady = false;
                                break;
                            }
                        }
                }
            }
            if (
                !route.LadderActive
                && mountReady
                && (adoptExit || direction * (target.Z - origin.Z) is >= -24 and <= 1200)
            )
            {
                route.LadderActive = true;
                route.LadderStarted = now;
                route.LadderYaw = face;
                route.LadderDirection = direction;
                route.LadderExitJumped = false;
                route.LadderExitJumpAt = -100;
                route.LadderAttached = false;
                route.LadderExiting = false;
                route.LadderAimYaw = pawn.EyeAngles.Y;
                route.LastLadderAim = now;
                route.LadderPeakZ = origin.Z;
                Console.WriteLine(
                    $"[ZRNavigation] LADDER BEGIN bot={controller.PlayerName}; point={index + 1}; direction={route.LadderDirection}; facing={route.LadderYaw:F1}; position={origin}"
                );
            }
            if (!route.LadderActive)
                continue;
            // A chain can cross short platforms without a separate walk marker.
            if (
                ladder
                && route.LadderAttached
                && pawn.MoveType == MoveType_t.MOVETYPE_WALK
                && (pawn.Flags & 1) != 0
                && route.LadderDirection > 0
                && target.Z > origin.Z + 16
            )
            {
                route.LadderAttached = false;
                route.LadderExiting = false;
                route.LadderYaw = face;
                route.LadderStarted = now;
            }
            route.LadderPeakZ = MathF.Max(route.LadderPeakZ, origin.Z);
            bool detached =
                pawn.MoveType == MoveType_t.MOVETYPE_WALK
                && (pawn.Flags & 1) != 0
                && (
                    ladder
                        && LadderApproachSteering.LeftApproach(
                            route.LadderAttached,
                            horizontal,
                            now - route.LadderStarted
                        )
                    || route.LadderDirection > 0 && origin.Z < route.LadderPeakZ - 64
                );
            if (detached)
            {
                route.LadderActive = false;
                route.LadderRetryAfter = now + (route.Inclined[index] ? .75f : 2f);
                Console.WriteLine(
                    $"[ZRNavigation] LADDER ABANDON bot={controller.PlayerName}; reason=left-ladder; position={origin}"
                );
                RejoinGroundRoute(route, pawn, now, "left-ladder");
                continue;
            }

            if (pawn.MoveType == MoveType_t.MOVETYPE_LADDER && !route.LadderAttached)
            {
                route.LadderAttached = true;
                if (ladder && route.LadderDirection > 0 && !route.LadderExiting && !route.Inclined[index])
                {
                    var normal = pawn.MovementServices.As<CCSPlayer_MovementServices>().LadderNormal;
                    float actual = LadderApproachSteering.ContactYaw(route.LadderYaw, normal.X, normal.Y);
                    if (actual != route.LadderYaw)
                    {
                        Console.WriteLine(
                            $"[ZRNavigation] LADDER FACE bot={controller.PlayerName}; point={index + 1}; recorded={route.LadderYaw:F0}; contact={actual:F0}"
                        );
                        route.LadderYaw = route.LadderAimYaw = actual;
                    }
                }
            }
            bool timeout = now - route.LadderStarted > 20;
            float exitTravel =
                (origin.X - route.LadderExitStartX) * route.LadderExitSideX
                + (origin.Y - route.LadderExitStartY) * route.LadderExitSideY;

            // A sideways exit into a crawl needs floor contact and lateral
            // travel. Turning back at the right height alone can drop the bot.
            bool sideLanded =
                route.LadderExiting
                && instruction.Movement == "crouch"
                && LadderExitSteering.OnExitSurface(
                    pawn.MoveType == MoveType_t.MOVETYPE_WALK,
                    (pawn.Flags & 1) != 0,
                    origin.Z,
                    route.LadderExitFloorZ,
                    exitTravel
                );
            bool landed =
                sideLanded
                || !ladder
                    && pawn.MoveType == MoveType_t.MOVETYPE_WALK
                    && (pawn.Flags & 1) != 0
                    && MathF.Abs(target.Z - origin.Z) < 24
                    && horizontal <= (instruction.Movement == "crouch" ? 28 : 128);
            if (timeout || landed)
            {
                // The exit probe already checked the corridor and landing. Hand the
                // bot directly to its takeoff before native movement can turn it back.
                if (landed && route.LadderExiting && instruction.Movement == "jump" && !route.Pursuing)
                {
                    pendingTakeoffs[pawn.Handle] = (route, route.Cursor, index, now, 0);
                    cornerInputs[pawn.Handle] = new(controller, target, now, 0, DirectWalk: true);
                }
                bool walkLanded = landed && route.LadderExiting && instruction.Movement == "walk";
                // First ground contact can still be on the edge. Keep walking to the
                // checked landing until the next sample takes over from the ladder.
                if (
                    walkLanded
                    && !route.Pursuing
                    && LadderExitSteering.DeckAhead(dx, dy, route.LadderExitYaw)
                )
                    cornerInputs[pawn.Handle] = new(controller, target, now, 4, DirectWalk: true);
                if (
                    (sideLanded || walkLanded)
                    && route.Cursor.AcceptLadderLanding(origin.X, origin.Y, origin.Z)
                )
                    route.LastProgress = now;
                route.LadderActive = false;
                route.LadderExiting = false;
                route.LadderRetryAfter = now + (landed ? .15f : 2f);
                route.LastIssue = -100;
                Console.WriteLine(
                    $"[ZRNavigation] LADDER END bot={controller.PlayerName}; timeout={timeout}; position={origin}"
                );
                continue;
            }
            active.Add(pawn.Handle);
            guidedLadders[pawn.Handle] = controller;
            // Stay aligned to the climbing face; only steer off toward the saved landing when its standing space is clear.
            float yaw = route.LadderYaw,
                pitch = route.LadderDirection > 0 ? -60 : 60;

            if (
                !route.LadderExiting
                && !ladder
                && MathF.Abs(target.Z - origin.Z) <= 48
                && horizontal <= 192
                && now - route.LastLadderExitProbe >= .25f
            )
            {
                route.LastLadderExitProbe = now;
                bool crouch = instruction.Movement == "crouch";
                // Slide along the ladder's plane toward the landing's side before turning onto the pipe.
                var side = LadderExitSteering.SideDirection(dx, dy, route.LadderYaw);
                float reach = Math.Clamp(dx * side.X + dy * side.Y, 20, 40);
                var exitTarget = crouch
                    ? new Vector(origin.X + side.X * reach, origin.Y + side.Y * reach, target.Z)
                    : target;
                var floor = Trace.TraceHullShape(
                    new Vector(exitTarget.X, exitTarget.Y, exitTarget.Z + 18),
                    new Vector(exitTarget.X, exitTarget.Y, exitTarget.Z - 24),
                    new Vector(-8, -8, 0),
                    new Vector(8, 8, 2),
                    pawn,
                    ladderGeometry
                );
                float exitZ = crouch ? origin.Z : exitTarget.Z + 2;
                var exit = Trace.TraceHullShape(
                    new Vector(origin.X, origin.Y, origin.Z + (crouch ? 0 : 2)),
                    new Vector(exitTarget.X, exitTarget.Y, exitZ),
                    new Vector(-16, -16, crouch ? 4 : 0),
                    new Vector(16, 16, crouch ? 54 : 72),
                    pawn,
                    ladderGeometry
                );
                bool levelReady = !crouch || LadderExitSteering.CanDismount(origin.Z, floor.EndPos.Z);
                if (
                    levelReady
                    && !exit.DidHit()
                    && !exit.IsAllSolid
                    && floor.DidHit()
                    && !floor.IsAllSolid
                    && floor.Normal.Z >= .5f
                )
                {
                    route.LadderExitYaw = MathF.Atan2(side.Y, side.X) * 180 / MathF.PI;
                    route.LadderExitSideX = side.X;
                    route.LadderExitSideY = side.Y;
                    route.LadderExitStartX = origin.X;
                    route.LadderExitStartY = origin.Y;
                    if (!crouch)
                        route.LadderExitYaw = MathF.Atan2(dy, dx) * 180 / MathF.PI;
                    route.LadderExiting = true;
                    route.LadderExitStarted = now;
                    route.LadderExitFloorZ = floor.EndPos.Z;
                    Console.WriteLine(
                        $"[ZRNavigation] LADDER EXIT bot={controller.PlayerName}; point={index + 1}; crouch={crouch}; mode={(crouch ? "side-slide" : "normal")}; side={side.X:F2},{side.Y:F2}; position={origin}"
                    );
                }
            }
            if (route.LadderExiting)
            {
                yaw = instruction.Movement == "crouch" ? route.LadderYaw : route.LadderExitYaw;
                pitch = instruction.Movement == "crouch" ? 0 : -20;
            }

            float moveX = MathF.Cos(yaw * MathF.PI / 180),
                moveY = MathF.Sin(yaw * MathF.PI / 180),
                speed = 250;
            if (route.LadderExiting && instruction.Movement == "crouch")
            {
                moveX = route.LadderExitSideX;
                moveY = route.LadderExitSideY;
            }
            if (ladder && !route.LadderAttached && pawn.MoveType == MoveType_t.MOVETYPE_WALK)
            {
                moveX = approach.X;
                moveY = approach.Y;
                if (approach.Aligning)
                    speed = 140;
            }
            // Keep facing into the ladder. Turning diagonally between rungs can
            // pull the bot off a narrow ladder or onto an adjacent face.
            if (
                ladder
                && route.LadderDirection > 0
                && !route.LadderExiting
                && !route.Inclined[index]
                && pawn.MoveType == MoveType_t.MOVETYPE_LADDER
            )
            {
                float steer = LadderApproachSteering.Centering(dx, dy, moveX, moveY);
                (moveX, moveY) = (moveX - moveY * steer, moveY + moveX * steer);
            }
            // Approach sloping consecutive rungs straight on. Keep the existing
            // side exit for a crouched landing.
            if ((route.Inclined[index] || crossDeck) && route.LadderDirection > 0 && !route.LadderExiting)
            {
                if (!ladder && pawn.MoveType == MoveType_t.MOVETYPE_LADDER)
                {
                    // Stay centred until the lip, before turning onto a clear landing.
                    pitch = target.Z - origin.Z > 48 ? -42 : -22;
                    float lateral = -dx * moveY + dy * moveX;
                    float steer = Math.Clamp(lateral / 72, -.2f, .2f);
                    (moveX, moveY) = (moveX - moveY * steer, moveY + moveX * steer);
                }
                if (crossDeck && horizontal > 1)
                {
                    moveX = dx / horizontal;
                    moveY = dy / horizontal;
                    yaw = MathF.Atan2(dy, dx) * 180 / MathF.PI;
                }
                if (ladder)
                {
                    yaw = face;
                    pitch = target.Z - origin.Z > 64 ? -42 : -23;
                    float angle = face * MathF.PI / 180,
                        fx = MathF.Cos(angle),
                        fy = MathF.Sin(angle);
                    float side = -dx * fy + dy * fx;
                    float correction = Math.Abs(side) < 6 ? 0 : Math.Clamp(side / 48, -.35f, .35f);
                    moveX = fx - fy * correction;
                    moveY = fy + fx * correction;
                    if (pawn.MoveType == MoveType_t.MOVETYPE_WALK)
                    {
                        if (approach.ForwardGap < -20 && target.Z > origin.Z + 24)
                        {
                            moveX = -fx;
                            moveY = -fy;
                            speed = 145;
                        }
                        else if (MathF.Abs(side) > 12)
                        {
                            moveX = approach.X;
                            moveY = approach.Y;
                            speed = 145;
                        }
                    }
                }
            }
            if (
                route.LipIndex == index
                && now < route.LipUntil
                && !route.LadderExiting
                && pawn.MoveType == MoveType_t.MOVETYPE_LADDER
            )
            {
                float sx = route.LipX - origin.X,
                    sy = route.LipY - origin.Y,
                    length = MathF.Sqrt(sx * sx + sy * sy);
                if (length > 5)
                {
                    moveX = sx / length;
                    moveY = sy / length;
                    pitch = 0;
                    speed = 145;
                }
                else
                    route.LipIndex = -1;
            }

            bool overhead =
                now < route.OverheadAttackUntil
                && pawn.MoveType == MoveType_t.MOVETYPE_LADDER
                && !route.LadderExiting;
            if (overhead)
                pitch = -85;

            // Turn the view gradually, then project the desired world direction
            // onto the new view axes so the bot keeps moving toward the landing.
            route.LadderAimYaw = LadderExitSteering.Turn(route.LadderAimYaw, yaw, now - route.LastLadderAim);
            route.LastLadderAim = now;
            yaw = route.LadderAimYaw;
            var bot = pawn.Bot;
            float radians = yaw * MathF.PI / 180;
            bot.LookPitch = pitch;
            bot.LookYaw = yaw;
            bot.InhibitLookAroundTimestamp = now + 1;
            bot.LookAtSpot.X = origin.X + MathF.Cos(radians) * 96;
            bot.LookAtSpot.Y = origin.Y + MathF.Sin(radians) * 96;
            bot.LookAtSpot.Z = origin.Z + pawn.ViewOffset.Z + 96 * MathF.Tan(-pitch * MathF.PI / 180);
            bot.LookAtSpotTimestamp = now;
            bot.LookAtSpotDuration = .5f;
            bot.LookAtSpotClearIfClose = false;
            bot.LookAtSpotAttack = false;
            pawn.EyeAngles.X = pitch;
            pawn.EyeAngles.Y = yaw;
            pawn.V_angle.X = pitch;
            pawn.V_angle.Y = yaw;
            float forward = moveX * MathF.Cos(radians) + moveY * MathF.Sin(radians),
                left = -moveX * MathF.Sin(radians) + moveY * MathF.Cos(radians);
            bot.ForwardSpeed = forward * speed;
            bot.LeftSpeed = left * speed;
            bot.IsRunning = true;
            pawn.MovementServices.CmdForwardMove = forward;
            pawn.MovementServices.CmdLeftMove = left;

            ulong pressed = overhead ? 1UL : 0;
            if (forward > .1f)
                pressed |= 8;
            else if (forward < -.1f)
                pressed |= 16;
            if (left > .1f)
                pressed |= 512;
            else if (left < -.1f)
                pressed |= 1024;
            bot.ButtonFlags = (bot.ButtonFlags & ~LadderMoveMask) | pressed;
            pawn.MovementServices.QueuedButtonDownMask =
                (pawn.MovementServices.QueuedButtonDownMask & ~LadderMoveMask) | pressed;
            pawn.MovementServices.QueuedButtonChangeMask |= LadderMoveMask;
        }
        foreach (var key in guidedLadders.Keys.Where(k => !active.Contains(k)).ToArray())
        {
            var c = guidedLadders[key];
            if (c.IsValid && c.PlayerPawn.Value is { IsValid: true } p && p.Handle == key)
                ClearLadderInput(p);
            guidedLadders.Remove(key);
        }
    }
}
