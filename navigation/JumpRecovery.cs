using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private sealed class RecoveryMemory
    {
        public float X,
            Y,
            Since,
            LastAttempt = -100,
            LastKnife = -100,
            RestUntil;
        public int Attempts,
            Cycle;
    }

    private const float ShortJumpHold = .42f;

    private sealed class JumpSequence
    {
        public required CCSPlayerController Controller;
        public float Started,
            JumpAt,
            JumpUntil,
            DuckUntil,
            MoveUntil,
            X,
            Y,
            StartZ,
            KnifeAt,
            PeakZ;
        public GraphPoint? PrecisionLanding,
            BoxLanding;
        public (float X, float Y)? Retreat;
        public bool Marker,
            Planned,
            StepOnly,
            AirEscape,
            Crouch,
            Auto,
            JumpReleased,
            DuckReleased,
            Air,
            Knife,
            KnifeStarted,
            KnifeReleased;
        public int Side,
            TakeoffPoint = -1,
            LandingPoint = -1;
    }

    private const ulong AttackMask = 1,
        JumpMask = 2,
        DuckMask = 4,
        MoveMask = 8 | 16 | 512 | 1024;
    private readonly Dictionary<nint, RecoveryMemory> recoveryMemory = new();
    private readonly Dictionary<nint, JumpSequence> jumpSequences = new();
    private readonly TraceOptions jumpCollision = new()
    {
        InteractsAs = Contents.Player,
        InteractsWith = Masks.All,
        InteractsExclude = Contents.Trigger,
    };
    private readonly Dictionary<
        nint,
        (AutomaticRoute Route, Nvm.Routes.GraphCursor Cursor, int Index, float Since, float Runway)
    > pendingTakeoffs = new();

    // A raised takeoff point directly above the bot offers no heading.
    // Use its only outgoing edge to climb up without choosing a branch.
    private bool TryClimbToTakeoff(AutomaticRoute route, Vector origin, Vector target, float now)
    {
        int from = route.Cursor.LastReached,
            to = route.Cursor.TargetIndex;
        if (
            now < route.NextBoxRetry
            || !RouteJump.RaisedCrouch(target.Z - origin.Z)
            || route.Graph.Next[to] is not [var exit]
        )
            return false;
        bool step =
            from >= 0
            && RouteJump.RetryStep(route.Traversal[from], route.Traversal[to], origin.X, origin.Y, origin.Z);
        float dx = target.X - origin.X,
            dy = target.Y - origin.Y;
        if (!step && dx * dx + dy * dy > 28 * 28)
            return false;
        var next = step && dx * dx + dy * dy >= 8 * 8 ? target : route.Points[exit];
        if (
            RouteJump.Direction(next.X - origin.X, next.Y - origin.Y) is not { } rise
            || !StartJumpPulse(route.Bot, true, rise.X, rise.Y, planned: true, marker: true)
        )
            return false;
        route.NextBoxRetry = now + 1.25f;
        return true;
    }

    private void FireTakeoffs()
    {
        if (pendingTakeoffs.Count == 0)
            return;
        foreach (var pair in pendingTakeoffs.ToArray())
        {
            var (route, cursor, index, since, runway) = pair.Value;
            var bot = route.Bot;
            if (
                Server.CurrentTime - since > .45f
                || automaticMapEnding
                || !automaticRoutes.TryGetValue(pair.Key, out var live)
                || live != route
                || route.Cursor != cursor
                || cursor.TargetIndex != index
                || cursor.Finished
                || route.Pursuing
                || !bot.IsValid
                || bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0, AbsOrigin: { } origin } pawn
                || pawn.Handle != pair.Key
            )
            {
                pendingTakeoffs.Remove(pair.Key);
                continue;
            }
            var p = route.Points[index];
            int radius = RouteJump.TakeoffRadius(
                cursor.LastReached >= 0 ? route.Traversal[cursor.LastReached] : null,
                route.Traversal[index],
                origin.Z
            );
            if (cornerInputs.TryGetValue(pair.Key, out var approach) && approach.DirectWalk)
                radius = Math.Max(radius, 16);
            if (
                (pawn.Flags & 33) != 1
                || pawn.MoveType != MoveType_t.MOVETYPE_WALK
                || jumpSequences.ContainsKey(pair.Key)
            )
                continue;
            float dx = p.X - origin.X,
                dy = p.Y - origin.Y,
                dz = p.Z - origin.Z;
            if (!RouteJump.AtTakeoff(dx, dy, dz, radius))
            {
                if (
                    !RouteJump.AtTakeoff(dx, dy, dz, 20)
                    || route.Graph.Next[index] is not [var next]
                    || !RouteJump.RunningAcross(
                        route.Traversal[index],
                        route.Traversal[next],
                        dx,
                        dy,
                        pawn.AbsVelocity.X,
                        pawn.AbsVelocity.Y
                    )
                )
                    continue;
                radius = 20;
            }
            pendingTakeoffs.Remove(pair.Key);
            if (cursor.Observe(origin.X, origin.Y, origin.Z, radius, 24, 8) == null)
                continue;
            cornerInputs.Remove(pair.Key);
            route.LastProgress = Server.CurrentTime;
            route.LastIssue = -100;
            if (route.Finished)
                continue;
            var landing = route.Points[cursor.TargetIndex];
            var v = pawn.AbsVelocity;
            float delay = runway / Math.Clamp(MathF.Sqrt(v.X * v.X + v.Y * v.Y), 220, 320);
            if (
                RouteJump.Direction(landing.X - origin.X, landing.Y - origin.Y) is { } aim
                && StartJumpPulse(bot, true, aim.X, aim.Y, planned: true, marker: true, runUp: delay)
            )
                Console.WriteLine(
                    $"[ZRNavigation] ROUTE JUMP bot={bot.PlayerName}; takeoff={index + 1}; next={cursor.TargetIndex + 1}; position={origin}"
                );
        }
    }

    private void RegisterJumpTools()
    {
        AddTimer(.1f, AutoRecoverZombies, TimerFlags.REPEAT);
        RegisterListener<Listeners.OnMapEnd>(CancelJumpPulses);
        AddCommand("css_zrnavjump", "Jump the single zombie for diagnosis", (p, c) =>
        {
            if (p == null || !AdminManager.PlayerHasPermissions(p, Config.AdminPermission))
                return;
            var bots = Utilities.GetPlayers().Where(x => x.IsBot && x.TeamNum is 2 or 3).ToArray();
            if (bots.Length != 1)
            {
                c.ReplyToCommand("Exactly one zombie is needed.");
                return;
            }
            c.ReplyToCommand(
                StartJumpPulse(bots[0], false) ? "Jump input sent." : "Zombie must be alive and grounded."
            );
        });
    }

    private static string? ActiveKnifeWeaponName(CCSPlayerPawn pawn) =>
        pawn.WeaponServices?.ActiveWeapon.Value is { IsValid: true } weapon ? weapon.DesignerName : null;

    private bool StartJumpPulse(
        CCSPlayerController controller,
        bool crouch,
        float dirX = 0,
        float dirY = 0,
        bool backoff = false,
        bool knife = false,
        bool planned = false,
        bool marker = false,
        (float X, float Y)? retreat = null,
        float runUp = 0
    )
    {
        if (
            !controller.IsValid
            || !controller.IsBot
            || controller.TeamNum is not (2 or 3)
            || controller.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
            || pawn.Bot == null
            || (pawn.Flags & 33) != 1
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || jumpSequences.ContainsKey(pawn.Handle)
        )
            return false;
        float now = Server.CurrentTime;
        bool automatic = dirX != 0 || dirY != 0;
        int side = recoveryMemory.TryGetValue(pawn.Handle, out var memory) && memory.Cycle % 2 != 0 ? -1 : 1;
        float preparation =
            planned ? RouteJump.RunUpSeconds
            : automatic
                ? (
                    Config.SideFirstSeconds
                    + Config.SideOppositeSeconds
                    + Config.SideReturnSeconds
                    + Config.PreJumpSeconds
                )
            : (crouch ? .3f : 0);
        // Closely spaced consecutive jumps have no room for a full run-up
        // or another 1.2 seconds of forward movement after landing.
        bool chain =
            planned
            && automaticRoutes.TryGetValue(pawn.Handle, out var path)
            && path.Cursor.LastReached >= 0
            && (
                path.Traversal[path.Cursor.LastReached].Movement == "wait"
                    && path.Traversal[path.Cursor.TargetIndex].Ride != null
                || RouteJump.ShortChain(
                    path.Traversal[path.Cursor.LastReached],
                    path.Traversal[path.Cursor.TargetIndex]
                )
            );
        bool stepExit = false;
        if (marker)
        {
            preparation = 0;
            if (automaticRoutes.TryGetValue(pawn.Handle, out var box) && box.Cursor.LastReached >= 0)
            {
                var v = pawn.AbsVelocity;
                stepExit = RouteJump.StepExit(box.Graph, box.Cursor.TargetIndex);
                preparation = RouteJump.BoxSettle(
                    box.Traversal[box.Cursor.LastReached],
                    box.Traversal[box.Cursor.TargetIndex],
                    v.X,
                    v.Y,
                    stepExit || RouteCrouch.IsBoxLanding(box.Graph, box.Cursor.TargetIndex)
                );
                // A clipped jump can otherwise retrigger duck several times a
                // second without ever letting the bot stand up.
                if (box.RestTakeoff == box.Cursor.LastReached && box.RestUntil > now)
                    preparation = Math.Max(preparation, box.RestUntil - now);
                if (preparation > 0)
                    Console.WriteLine(
                        $"[ZRJumpRecovery] ALIGN TAKEOFF bot={controller.PlayerName}; point={box.Cursor.LastReached + 1}; speed={v.X:F0},{v.Y:F0}; seconds={preparation}"
                    );
            }
        }
        preparation = Math.Max(preparation, runUp);
        if (retreat != null)
            preparation = .58f;
        jumpSequences[pawn.Handle] = new()
        {
            Controller = controller,
            Retreat = retreat,
            Marker = marker,
            Planned = planned,
            Started = now,
            JumpAt = now + preparation,
            JumpUntil = now + preparation + Config.JumpPressSeconds,
            DuckUntil = now + preparation + Config.DuckAfterJumpSeconds,
            MoveUntil =
                now
                + preparation
                + (
                    chain ? ShortJumpHold
                    : planned ? 1.2f
                    : Config.ForwardAfterJumpSeconds
                ),
            X = dirX,
            Y = dirY,
            StartZ = pawn.AbsOrigin!.Z,
            Crouch = crouch,
            Auto = automatic,
            Side = side,
            Knife = knife,
            KnifeAt =
                now
                + (
                    automatic
                        ? Config.SideFirstSeconds + Config.SideOppositeSeconds + Config.SideReturnSeconds
                        : 0
                ),
        };
        if (planned && retreat == null && automaticRoutes.TryGetValue(pawn.Handle, out var route))
        {
            jumpSequences[pawn.Handle].TakeoffPoint = route.Cursor.LastReached;
            jumpSequences[pawn.Handle].LandingPoint = route.Cursor.TargetIndex;
            int start = route.Cursor.LastReached,
                end = route.Cursor.TargetIndex;
            if (
                start >= 0
                && (
                    RouteCrouch.SteerLanding(route.Graph, end, pawn.AbsOrigin!.Z, marker)
                    || stepExit
                    || marker
                        && (
                            RouteJump.ShortChain(route.Traversal[start], route.Traversal[end])
                            || RouteJump.LevelLanding(route.Traversal[start], route.Traversal[end])
                            || RouteJump.LadderLanding(route.Traversal[start], route.Traversal[end])
                        )
                )
            )
                jumpSequences[pawn.Handle].BoxLanding = route.Traversal[end];
            if (
                marker
                && start >= 0
                && route.Graph.Next[end] is [var next]
                && RouteJump.PrecisionTurn(
                    route.Traversal[start],
                    route.Traversal[end],
                    route.Traversal[next]
                )
            )
                jumpSequences[pawn.Handle].PrecisionLanding = route.Traversal[end];
        }
        crouchInputs.Remove(pawn.Handle);
        ApplyJumpPulse();
        return true;
    }

    private bool StartStepPulse(
        CCSPlayerController controller,
        CCSPlayerPawn pawn,
        float x,
        float y,
        bool airEscape = false
    )
    {
        if (
            jumpSequences.ContainsKey(pawn.Handle)
            || (!airEscape && (pawn.Flags & 33) != 1)
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
        )
            return false;
        float now = Server.CurrentTime;
        jumpSequences[pawn.Handle] = new()
        {
            Controller = controller,
            Started = now,
            AirEscape = airEscape,
            MoveUntil = now + (airEscape ? .25f : .65f),
            X = x,
            Y = y,
            StartZ = pawn.AbsOrigin!.Z,
            Auto = true,
            StepOnly = true,
            JumpReleased = true,
        };
        Console.WriteLine(
            airEscape
                ? $"[ZRJumpRecovery] AIR ESCAPE bot={controller.PlayerName}; position={pawn.AbsOrigin}"
                : $"[ZRJumpRecovery] LOW STEP bot={controller.PlayerName}; order=forward-only; duration=0.65; position={pawn.AbsOrigin}"
        );
        ApplyJumpPulse();
        return true;
    }

    private void ApplyJumpPulse()
    {
        foreach (var pair in jumpSequences.ToArray())
        {
            var sequence = pair.Value;
            var controller = sequence.Controller;
            if (
                !controller.IsValid
                || !controller.IsBot
                || controller.TeamNum is not (2 or 3)
                || controller.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
                || pawn.Handle != pair.Key
                || pawn.Bot == null
            )
            {
                jumpSequences.Remove(pair.Key);
                continue;
            }
            var move = pawn.MovementServices;
            if (move == null)
                continue;
            float now = Server.CurrentTime,
                elapsed = now - sequence.Started;
            sequence.PeakZ = MathF.Max(sequence.PeakZ, pawn.AbsOrigin!.Z - sequence.StartZ);
            if (!sequence.StepOnly && (pawn.MoveType != MoveType_t.MOVETYPE_WALK || (pawn.Flags & 32) != 0))
            {
                ClearJumpSequence(pawn, sequence);
                jumpSequences.Remove(pair.Key);
                continue;
            }
            if (sequence.AirEscape && now >= sequence.MoveUntil)
            {
                ClearJumpSequence(pawn, sequence);
                jumpSequences.Remove(pair.Key);
                continue;
            }
            if (!sequence.Air && (pawn.Flags & 1) == 0)
            {
                sequence.Air = true;
                Console.WriteLine(
                    $"[ZRJumpRecovery] AIRBORNE bot={controller.PlayerName}; vz={pawn.AbsVelocity.Z:F1}; height={pawn.AbsOrigin!.Z - sequence.StartZ:F1}"
                );
            }
            if (sequence.StepOnly && (pawn.MoveType != MoveType_t.MOVETYPE_WALK || (pawn.Flags & 32) != 0))
            {
                ClearJumpSequence(pawn, sequence);
                jumpSequences.Remove(pair.Key);
                continue;
            }
            if (sequence.Marker && sequence.Air && (pawn.Flags & 1) != 0 && now > sequence.JumpUntil)
                sequence.MoveUntil = now;
            if (
                sequence.Auto
                && RouteJump.HoldForward(
                    now,
                    sequence.MoveUntil,
                    sequence.MoveUntil + 1,
                    sequence.Air && (pawn.Flags & 1) == 0
                )
            )
            {
                float x = sequence.X,
                    y = sequence.Y,
                    speed = Config.ForwardSpeed;
                if (
                    !sequence.StepOnly
                    && !sequence.Planned
                    && (
                        elapsed < Config.SideFirstSeconds
                        || elapsed >= Config.SideFirstSeconds + Config.SideOppositeSeconds
                            && elapsed
                                < Config.SideFirstSeconds
                                    + Config.SideOppositeSeconds
                                    + Config.SideReturnSeconds
                    )
                )
                {
                    x = -sequence.Y * sequence.Side;
                    y = sequence.X * sequence.Side;
                    speed = Config.SideSpeed;
                }
                else if (
                    !sequence.StepOnly
                    && !sequence.Planned
                    && elapsed < Config.SideFirstSeconds + Config.SideOppositeSeconds
                )
                {
                    x = sequence.Y * sequence.Side;
                    y = -sequence.X * sequence.Side;
                    speed = Config.SideSpeed;
                }
                // Only replay cached input here. The sampled update checked floor and hull.
                if (sequence.Retreat is { } retreat && elapsed < .25f)
                    (x, y) = retreat;
                float yaw = pawn.EyeAngles.Y * MathF.PI / 180f,
                    forward = x * MathF.Cos(yaw) + y * MathF.Sin(yaw),
                    left = -x * MathF.Sin(yaw) + y * MathF.Cos(yaw);
                if (sequence.Marker || sequence.BoxLanding != null)
                {
                    // Face the landing throughout the jump. Native look changes must not turn
                    // a forward press into a sideways strafe while airborne.
                    if (sequence.BoxLanding is { } box && pawn.AbsOrigin is { } feet)
                    {
                        var v = pawn.AbsVelocity;
                        if (
                            RouteTerrain.SteerAgainstDrift(box.X - feet.X, box.Y - feet.Y, v.X, v.Y) is
                            { } aim
                        )
                            (x, y) = aim;
                    }
                    float face = MathF.Atan2(y, x) * 180 / MathF.PI;
                    pawn.Bot.LookYaw = face;
                    pawn.Bot.LookPitch = 0;
                    pawn.Bot.InhibitLookAroundTimestamp = now + .2f;
                    pawn.EyeAngles.Y = face;
                    pawn.V_angle.Y = face;
                    forward = 1;
                    left = 0;
                    if (sequence.Air && sequence.PrecisionLanding is { } goal && pawn.AbsOrigin is { } pos)
                    {
                        var vel = pawn.AbsVelocity;
                        if (
                            RouteJump.Brake(
                                now - sequence.JumpAt,
                                (goal.X - pos.X) * x + (goal.Y - pos.Y) * y,
                                vel.X * x + vel.Y * y,
                                pos.Z - goal.Z,
                                vel.Z
                            )
                        )
                            forward = -1;
                    }
                }
                pawn.Bot.IsRunning = true;
                pawn.Bot.ForwardSpeed = forward * speed;
                pawn.Bot.LeftSpeed = left * speed;
                move.CmdForwardMove = forward;
                move.CmdLeftMove = left;
                ulong pressed = 0;
                if (forward > .1f)
                    pressed |= 8;
                else if (forward < -.1f)
                    pressed |= 16;
                if (left > .1f)
                    pressed |= 512;
                else if (left < -.1f)
                    pressed |= 1024;
                pawn.Bot.ButtonFlags = (pawn.Bot.ButtonFlags & ~MoveMask) | pressed;
                move.QueuedButtonDownMask = (move.QueuedButtonDownMask & ~MoveMask) | pressed;
                move.QueuedButtonChangeMask |= MoveMask;
            }
            if (sequence.Knife && !sequence.KnifeReleased && now >= sequence.KnifeAt)
            {
                if (
                    ObstacleKnifePulse.Hold(now, sequence.KnifeAt)
                    && ObstacleKnifePulse.IsKnife(ActiveKnifeWeaponName(pawn))
                )
                {
                    pawn.Bot.ButtonFlags |= AttackMask;
                    move.QueuedButtonDownMask |= AttackMask;
                    move.QueuedButtonChangeMask |= AttackMask;
                    if (!sequence.KnifeStarted)
                    {
                        sequence.KnifeStarted = true;
                        Console.WriteLine(
                            $"[ZRJumpRecovery] KNIFE bot={controller.PlayerName}; obstacle recovery swing"
                        );
                    }
                }
                else
                {
                    pawn.Bot.ButtonFlags &= ~AttackMask;
                    move.QueuedButtonDownMask &= ~AttackMask;
                    move.QueuedButtonChangeMask |= AttackMask;
                    sequence.KnifeReleased = true;
                }
            }
            if (!sequence.StepOnly && now >= sequence.JumpAt && !sequence.JumpReleased)
            {
                if (now < sequence.JumpUntil)
                {
                    pawn.Bot.ButtonFlags |= JumpMask;
                    move.QueuedButtonDownMask |= JumpMask;
                    move.QueuedButtonChangeMask |= JumpMask;
                }
                else
                {
                    pawn.Bot.ButtonFlags &= ~JumpMask;
                    move.QueuedButtonDownMask &= ~JumpMask;
                    move.QueuedButtonChangeMask |= JumpMask;
                    sequence.JumpReleased = true;
                }
            }
            float duckDelay = sequence.Planned ? RouteJump.BoxDuckDelay : .12f;
            bool duckNow =
                sequence.Crouch && RouteJump.DuckDuring(now, sequence.JumpAt, sequence.DuckUntil, duckDelay);
            if (duckNow)
            {
                pawn.Bot.IsCrouching = true;
                pawn.Bot.ButtonFlags |= DuckMask;
                move.QueuedButtonDownMask |= DuckMask;
                move.QueuedButtonChangeMask |= DuckMask;
            }
            else if (sequence.Crouch && now < sequence.JumpAt + duckDelay)
            {
                pawn.Bot.IsCrouching = false;
                pawn.Bot.ButtonFlags &= ~DuckMask;
                move.QueuedButtonDownMask &= ~DuckMask;
                move.QueuedButtonChangeMask |= DuckMask;
            }
            else if (sequence.Crouch && !sequence.DuckReleased && now >= sequence.DuckUntil)
            {
                pawn.Bot.IsCrouching = false;
                pawn.Bot.ButtonFlags &= ~DuckMask;
                move.QueuedButtonDownMask &= ~DuckMask;
                move.QueuedButtonChangeMask |= DuckMask;
                sequence.DuckReleased = true;
            }
            if (
                !RouteJump.HoldForward(
                    now,
                    sequence.MoveUntil,
                    sequence.MoveUntil + 1,
                    sequence.Air && (pawn.Flags & 1) == 0
                )
            )
            {
                Console.WriteLine(
                    $"[ZRJumpRecovery] COMPLETE bot={controller.PlayerName}; planned={sequence.Planned}; airborne={sequence.Air}; peak={sequence.PeakZ:F1}; delta={pawn.AbsOrigin!.Z - sequence.StartZ:F1}; position={pawn.AbsOrigin}"
                );
                ClearJumpSequence(pawn, sequence);
                jumpSequences.Remove(pair.Key);
                if (
                    sequence.Planned
                    && sequence.TakeoffPoint >= 0
                    && automaticRoutes.TryGetValue(pawn.Handle, out var retry)
                    && retry.Cursor.TargetIndex == sequence.LandingPoint
                    && RouteJump.FailedRaisedLanding(
                        retry.Points[sequence.LandingPoint].Z,
                        pawn.AbsOrigin.Z,
                        (pawn.Flags & 1) != 0
                    )
                    && (!sequence.Marker || RetryMarkedTakeoff(retry, sequence, pawn))
                    && retry.Cursor.RecoverAt(sequence.TakeoffPoint)
                )
                {
                    if (sequence.BoxLanding is { Movement: "crouch" } && sequence.Air && sequence.PeakZ < 18)
                    {
                        retry.RestTakeoff = sequence.TakeoffPoint;
                        retry.RestUntil = now + 1;
                    }
                    retry.LastIssue = -100;
                    retry.LastProgress = now;
                    retry.Pursuing = false;
                    Console.WriteLine(
                        $"[ZRJumpRecovery] RETRY APPROACH bot={controller.PlayerName}; takeoff={sequence.TakeoffPoint + 1}; landing={sequence.LandingPoint + 1}; position={pawn.AbsOrigin}"
                    );
                }
            }
        }
    }

    private static void ClearJumpSequence(CCSPlayerPawn pawn, JumpSequence sequence)
    {
        if (pawn.Bot == null || pawn.MovementServices == null)
            return;
        ulong mask =
            (sequence.StepOnly ? 0 : JumpMask)
            | (sequence.Crouch ? DuckMask : 0)
            | (sequence.Auto ? MoveMask : 0)
            | (sequence.Knife && !sequence.KnifeReleased ? AttackMask : 0);
        pawn.Bot.ButtonFlags &= ~mask;
        pawn.MovementServices.QueuedButtonDownMask &= ~mask;
        pawn.MovementServices.QueuedButtonChangeMask |= mask;
        if (sequence.Crouch)
            pawn.Bot.IsCrouching = false;
    }

    private void CancelJumpPulses()
    {
        foreach (var pair in jumpSequences)
        {
            var c = pair.Value.Controller;
            if (
                c.IsValid
                && c.IsBot
                && c.PlayerPawn.Value is { IsValid: true } pawn
                && pawn.Handle == pair.Key
            )
                ClearJumpSequence(pawn, pair.Value);
        }
        jumpSequences.Clear();
        recoveryMemory.Clear();
    }

    private static bool RetryMarkedTakeoff(AutomaticRoute route, JumpSequence jump, CCSPlayerPawn pawn)
    {
        var origin = pawn.AbsOrigin!;
        var from = route.Traversal[jump.TakeoffPoint];
        // Returning to the launch marker can walk a bot off a narrow step.
        if (RouteJump.RetryStep(from, route.Traversal[jump.LandingPoint], origin.X, origin.Y, origin.Z))
            return false;
        return RouteJump.RetryFromStart(
            origin.X - from.X,
            origin.Y - from.Y,
            origin.Z - from.Z,
            jump.X,
            jump.Y
        );
    }

    // A bot can keep hopping in a corner without ever becoming "grounded for
    // ten seconds". Give it a new run-up without changing its graph cursor.
    private bool TryObstacleRetry(AutomaticRoute route, CCSPlayerPawn pawn, Vector origin, float now)
    {
        int index = route.Cursor.TargetIndex;
        if (
            !Config.EnableAutomaticJumpRecovery
            || route.Finished
            || route.Pursuing
            || route.WaitingAtPoint
            || route.LadderActive
            || route.LadderExiting
            || route.DropColumn != null
            || route.BoxRunUp != null
            || route.NarrowLane
            || route.Traversal[index].Movement != "walk"
            || now < route.StackReleasedUntil
            || now < route.DockHeldUntil
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || pawn.WaterLevel > .2f
            || attackPointRuns.ContainsKey(pawn.Handle)
            || breakableInputs.ContainsKey(pawn.Handle)
            || crouchInputs.ContainsKey(pawn.Handle)
            || swimmingInputs.ContainsKey(pawn.Handle)
            || (productiveBotAttacks.TryGetValue(pawn.Handle, out var hit) && now - hit < 2)
        )
            return false;

        if (jumpSequences.ContainsKey(pawn.Handle) || (pawn.Flags & 32) != 0)
            return false;
        bool airborne = (pawn.Flags & 1) == 0;
        var goal = route.Points[index];
        float dx = goal.X - origin.X,
            dy = goal.Y - origin.Y;
        bool stepUp =
            RouteJump.RaisedCrouch(goal.Z - origin.Z) && dx * dx + dy * dy is >= 48 * 48 and <= 336 * 336;
        int side = route.Retry.Observe(index, now, origin.X, origin.Y, origin.Z, !airborne, stepUp);
        if (side == 0)
            return false;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        if (distance < 48 || distance > 600 || Math.Abs(goal.Z - origin.Z) > 72)
            return false;
        dx /= distance;
        dy /= distance;
        // When wedged on a steep face the origin itself may be unsupported.
        // Require two walkable samples under the escape lane instead.
        float maxDrop = airborne ? 68 : 18;
        for (int attempt = 0; attempt < 5; attempt++, side = -side)
        {
            // A corner may block both diagonals. Try a pure strafe next.
            float back =
                attempt < 2 ? .6f
                : attempt == 4 ? 1
                : 0;
            float lateral =
                attempt < 2 ? .8f
                : attempt == 4 ? 0
                : 1;
            float x = -back * dx - lateral * dy * side,
                y = -back * dy + lateral * dx * side;
            float sx = origin.X + x * 58,
                sy = origin.Y + y * 58;
            if (
                !SupportedFoot(pawn, sx, sy, origin.Z, maxDrop, out float floor)
                || !SupportedFoot(
                    pawn,
                    origin.X + x * 29,
                    origin.Y + y * 29,
                    origin.Z,
                    maxDrop,
                    out float mid
                )
                || Math.Abs(mid - floor) > 18
                || Math.Max(mid, floor) > origin.Z + 18
            )
                continue;
            var trace = Trace.TraceHullShape(
                new Vector(origin.X, origin.Y, origin.Z + 2),
                new Vector(sx, sy, Math.Max(origin.Z, floor) + 2),
                new Vector(-15, -15, 0),
                new Vector(15, 15, 68),
                pawn,
                ladderGeometry
            );
            if (trace.IsAllSolid || trace.DidHit())
                continue;
            if (airborne)
            {
                if (!StartStepPulse(route.Bot, pawn, x, y, airEscape: true))
                    return false;
            }
            else if (!StartJumpPulse(route.Bot, true, dx, dy, planned: true, retreat: (x, y)))
                return false;
            cornerInputs.Remove(pawn.Handle);
            Console.WriteLine(
                $"[ZRJumpRecovery] RETREAT bot={route.Bot.PlayerName}; point={index + 1}; side={side}; airborne={airborne}; position={origin}"
            );
            return true;
        }
        return false;
    }

    private void AutoRecoverZombies()
    {
        if (!Config.EnableAutomaticJumpRecovery || !NavMem.Ready)
            return;
        var live = new HashSet<nint>();
        foreach (var controller in Utilities.GetPlayers().Where(p => p.IsBot && p.TeamNum is 2 or 3))
        {
            if (
                AppDomain.CurrentDomain.GetData("Nvm.ZRTools.CTActor") is nint ctHandle
                && ctHandle == controller.Handle
            )
                continue;
            if (
                controller.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
                || pawn.Bot == null
                || pawn.AbsOrigin == null
            )
                continue;
            live.Add(pawn.Handle);
            RecoverObstacle(controller, pawn);
        }
        foreach (var key in recoveryMemory.Keys.Where(k => !live.Contains(k)).ToArray())
            recoveryMemory.Remove(key);
    }

    // Run the collision probe only when other controllers have released input.
    // A low step can be handled before the bot qualifies as stuck.
    private void RecoverObstacle(CCSPlayerController controller, CCSPlayerPawn pawn)
    {
        if (
            automaticRoutes.TryGetValue(pawn.Handle, out var pending)
            && (
                pending.JumpReanchorPending
                || pending.WaitingAtPoint
                || Server.CurrentTime < pending.DockHeldUntil
                || Server.CurrentTime < pending.StackReleasedUntil
            )
        )
            return;
        if (
            attackPointRuns.TryGetValue(pawn.Handle, out var attackRun)
            && !Nvm.Routes.RouteAttack.AllowObstacleRecovery(attackRun.Cycle.Phase)
        )
            return;
        if (
            cornerInputs.ContainsKey(pawn.Handle)
            || crouchInputs.ContainsKey(pawn.Handle)
            || breakableInputs.ContainsKey(pawn.Handle)
            || pawn.Bot == null
            || pawn.AbsOrigin == null
            || jumpSequences.ContainsKey(pawn.Handle)
            || swimmingInputs.ContainsKey(pawn.Handle)
        )
            return;
        if (automaticRoutes.TryGetValue(pawn.Handle, out var climbing) && climbing.LadderActive)
            return;
        var origin = pawn.AbsOrigin;
        float now = Server.CurrentTime;
        if (!recoveryMemory.TryGetValue(pawn.Handle, out var memory))
        {
            memory = new()
            {
                X = origin.X,
                Y = origin.Y,
                Since = now,
            };
            recoveryMemory[pawn.Handle] = memory;
            return;
        }
        if (
            Math.Pow(origin.X - memory.X, 2) + Math.Pow(origin.Y - memory.Y, 2)
            > Config.ProgressDistance * Config.ProgressDistance
        )
        {
            memory.X = origin.X;
            memory.Y = origin.Y;
            memory.Since = now;
            memory.Attempts = 0;
        }
        if ((pawn.Flags & 33) != 1 || pawn.MoveType != MoveType_t.MOVETYPE_WALK)
            return;

        // Look ahead along the native path before falling back to the route
        // or a visible enemy. A bot can face a player while moving elsewhere.
        Vector? directionTarget = null;
        bool hasPath = TryReadPathSnapshot(pawn.Bot, out var path, out _) && path.Nodes.Length > 0;
        if (hasPath)
        {
            for (int i = Math.Clamp(path.Index, 0, path.Nodes.Length - 1); i < path.Nodes.Length; i++)
            {
                var point = path.Nodes[i].Position;
                if (Math.Pow(point.X - origin.X, 2) + Math.Pow(point.Y - origin.Y, 2) > 40 * 40)
                {
                    directionTarget = point;
                    break;
                }
            }
        }
        // A stale native endpoint must not send obstacle recovery back toward an old waypoint.
        if (
            automaticRoutes.TryGetValue(pawn.Handle, out var automatic)
            && !automatic.Pursuing
            && !automatic.Finished
        )
        {
            var target = automatic.Points[automatic.Cursor.TargetIndex];
            if (
                !hasPath
                || Math.Pow(path.Nodes[^1].Position.X - target.X, 2)
                    + Math.Pow(path.Nodes[^1].Position.Y - target.Y, 2)
                    > 32 * 32
            )
                directionTarget = target;
        }
        var enemy = pawn.Bot.Enemy.Value;
        if (
            AppDomain.CurrentDomain.GetData("Nvm.ZRTools.CTActor") is not nint
            && directionTarget == null
            && automatic?.Cursor.RouteLocked != true
            && controller.TeamNum == 2
            && pawn.Bot.IsEnemyVisible
            && enemy is { IsValid: true, LifeState: 0, TeamNum: 3 }
            && enemy.AbsOrigin != null
        )
            directionTarget = enemy.AbsOrigin;
        if (directionTarget == null)
            return;
        double dx = directionTarget.X - origin.X,
            dy = directionTarget.Y - origin.Y,
            length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 40)
            return;
        float x = origin.X + (float)(dx / length) * 48,
            y = origin.Y + (float)(dy / length) * 48;
        var mins = new Vector(-16, -16, 0);
        // Detect a walkable sill before native avoidance turns the bot back. No jump/sidestep is needed.
        if (now - memory.LastAttempt >= 1.5f)
        {
            var feet = Trace.TraceHullShape(
                new Vector(origin.X, origin.Y, origin.Z + 2),
                new Vector(x, y, origin.Z + 2),
                mins,
                new Vector(16, 16, 24),
                pawn,
                jumpCollision
            );
            var blocker = feet.HitEntity();
            if (feet.DidHit() && !feet.IsAllSolid && (!blocker.IsValid || blocker.DesignerName != "player"))
            {
                var lift = Trace.TraceHullShape(
                    new Vector(origin.X, origin.Y, origin.Z + 2),
                    new Vector(origin.X, origin.Y, origin.Z + 18),
                    mins,
                    new Vector(16, 16, 72),
                    pawn,
                    jumpCollision
                );
                var raised = Trace.TraceHullShape(
                    new Vector(origin.X, origin.Y, origin.Z + 18),
                    new Vector(x, y, origin.Z + 18),
                    mins,
                    new Vector(16, 16, 72),
                    pawn,
                    jumpCollision
                );
                var support = Trace.TraceHullShape(
                    new Vector(x, y, origin.Z + 20),
                    new Vector(x, y, origin.Z - 8),
                    mins,
                    new Vector(16, 16, 2),
                    pawn,
                    jumpCollision
                );
                if (
                    LowStepRecovery.CanWalkOver(
                        true,
                        !lift.DidHit() && !lift.IsAllSolid,
                        !raised.DidHit() && !raised.IsAllSolid,
                        support.DidHit(),
                        support.IsAllSolid,
                        support.Normal.Z,
                        support.EndPos.Z - origin.Z
                    ) && StartStepPulse(controller, pawn, (float)(dx / length), (float)(dy / length))
                )
                {
                    memory.LastAttempt = now;
                    return;
                }
            }
        }
        if (
            now - memory.Since < Config.StuckSeconds
            || now - memory.LastAttempt < Config.RecoveryCooldownSeconds
            || now < memory.RestUntil
        )
            return;
        if (memory.Attempts >= Config.RecoveryAttemptsBeforeRest)
        {
            memory.Attempts = 0;
            memory.RestUntil = now + Config.RecoveryRestSeconds;
            return;
        }

        // Reserve the slower sidestep and jump for a real obstacle above
        // step height. A player crossing the path must not trigger a swing.
        var low = Trace.TraceHullShape(
            new Vector(origin.X, origin.Y, origin.Z + 18),
            new Vector(x, y, origin.Z + 18),
            mins,
            new Vector(16, 16, 24),
            pawn,
            jumpCollision
        );
        if (!low.DidHit() && low.Fraction >= .98f)
            return;
        var hit = low.HitEntity();
        if (hit.IsValid && hit.DesignerName == "player")
            return;
        var head = Trace.TraceHullShape(
            new Vector(origin.X, origin.Y, origin.Z + 1),
            new Vector(origin.X, origin.Y, origin.Z + 52),
            mins,
            new Vector(16, 16, 72),
            pawn,
            jumpCollision
        );
        bool crouch = RouteJump.UseCrouch(head.DidHit(), memory.Cycle);
        bool knife =
            !KnifeLaneBlocked(pawn, origin, (float)(64 * dx / length), (float)(64 * dy / length))
            && ObstacleKnifePulse.CanStart(now, memory.LastKnife, ActiveKnifeWeaponName(pawn))
            && (pawn.Bot.ButtonFlags & AttackMask) == 0
            && (
                pawn.MovementServices == null
                || (pawn.MovementServices.QueuedButtonDownMask & AttackMask) == 0
            );
        if (StartJumpPulse(controller, crouch, (float)(dx / length), (float)(dy / length), true, knife))
        {
            if (knife)
                memory.LastKnife = now;
            memory.Attempts++;
            memory.Cycle++;
            memory.LastAttempt = now;
            Console.WriteLine(
                $"[ZRJumpRecovery] SEQUENCE bot={controller.PlayerName}; attempt={memory.Attempts}; cycle={memory.Cycle}; crouch={crouch}; order=side-side-forward-jump; direction={(float)(dx / length):F2},{(float)(dy / length):F2}; position={origin}"
            );
        }
    }
}
