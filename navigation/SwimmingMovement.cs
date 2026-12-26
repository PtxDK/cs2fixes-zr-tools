using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace BotNav;

public partial class BotNavPlugin
{
    private sealed record SwimInput(CCSPlayerController Controller, SwimDirection Direction, float UpdatedAt);

    private readonly Dictionary<nint, SwimInput> swimmingInputs = new();
    private readonly Dictionary<nint, float> swimmingLogTimes = new();
    private const ulong SwimMask = 8 | 16 | 512 | 1024 | 2 | 4;

    private static int OldWaterLevel(CCSPlayerPawn pawn) =>
        pawn.MovementServices?.As<CCSPlayer_MovementServices>().OldWaterLevel ?? 0;

    private static void ClearSwimInput(CCSPlayerPawn pawn)
    {
        if (pawn.Bot == null || pawn.MovementServices is not { } move)
            return;
        pawn.Bot.ForwardSpeed = pawn.Bot.LeftSpeed = 0;
        pawn.Bot.IsCrouching = false;
        move.CmdForwardMove = move.CmdLeftMove = move.CmdUpMove = 0;
        pawn.Bot.ButtonFlags &= ~SwimMask;
        move.QueuedButtonDownMask &= ~SwimMask;
        move.QueuedButtonChangeMask |= SwimMask;
    }

    private void RemoveSwimming(CCSPlayerPawn pawn)
    {
        if (swimmingInputs.Remove(pawn.Handle))
            ClearSwimInput(pawn);
        swimmingLogTimes.Remove(pawn.Handle);
    }

    private void ClearSwimming()
    {
        foreach (var pair in swimmingInputs)
            if (
                pair.Value.Controller is { IsValid: true } bot
                && bot.PlayerPawn.Value is { IsValid: true } pawn
                && pawn.Handle == pair.Key
            )
                ClearSwimInput(pawn);
        swimmingInputs.Clear();
        swimmingLogTimes.Clear();
    }

    // Called only by the existing 250 ms automatic-route update: no extra route scan timer.
    private void UpdateSwimming(AutomaticRoute route, CCSPlayerPawn pawn, float now, bool pursuing)
    {
        if (
            pawn.AbsOrigin is not { } origin
            || pawn.Bot == null
            || !SwimmingSteering.Active(
                pawn.WaterLevel,
                OldWaterLevel(pawn),
                (pawn.Flags & 32) != 0,
                pawn.MoveType == MoveType_t.MOVETYPE_WALK
            )
            || route.Finished && !pursuing
        )
        {
            route.SwimStall.Reset();
            RemoveSwimming(pawn);
            return;
        }
        var target =
            pursuing && route.HasEnemyPosition
                ? new Vector(route.EnemyX, route.EnemyY, route.EnemyZ)
                : route.Points[route.Cursor.TargetIndex];
        if (jumpSequences.Remove(pawn.Handle, out var jump))
            ClearJumpSequence(pawn, jump);
        bool climbing = route.LadderActive || route.LadderExiting;
        route.LadderActive = false;
        if (
            !pursuing
            && !climbing
            && !route.WaitingAtPoint
            && now >= route.NextSwimRejoin
            && now - route.LastProgress >= 2
            && SwimmingSteering.PassedTarget(route.Graph, route.Cursor, origin.X, origin.Y, origin.Z)
                is int onward
            && onward >= 0
        )
        {
            route.NextSwimRejoin = now + 2;
            var q = route.Points[onward];
            int old = route.Cursor.TargetIndex;
            var lane = Trace.TraceHullShape(
                new Vector(origin.X, origin.Y, origin.Z + 4),
                new Vector(q.X, q.Y, q.Z + 4),
                new Vector(-16, -16, 0),
                new Vector(16, 16, 54),
                pawn,
                ladderGeometry
            );
            if (!lane.DidHit() && !lane.IsAllSolid && route.Cursor.RecoverAt(onward))
            {
                route.LastProgress = now;
                route.LastIssue = -100;
                route.GroundTarget = -1;
                route.SwimStall.Reset();
                recoveryMemory.Remove(pawn.Handle);
                target = q;
                Console.WriteLine(
                    $"[ZRNavigation] SWIM ONWARD bot={route.Bot.PlayerName}; old={old + 1}; entry={onward + 1}; traversal_success=False"
                );
            }
        }
        if (
            !pursuing
            && !climbing
            && !route.WaitingAtPoint
            && now >= route.NextSwimRejoin
            && now - route.LastProgress >= 2
            && SwimmingSteering.PreviousMount(route.Graph, route.Cursor, origin.X, origin.Y, origin.Z)
                is int mount
            && mount >= 0
        )
        {
            route.NextSwimRejoin = now + 2;
            var q = route.Points[mount];
            int old = route.Cursor.TargetIndex;
            // Check the approach in the water, ending just short of the ladder face.
            float dx = q.X - origin.X,
                dy = q.Y - origin.Y,
                d = MathF.Sqrt(dx * dx + dy * dy);
            float fraction = d > 28 ? 1 - 28 / d : 0;
            var lane = Trace.TraceHullShape(
                new Vector(origin.X, origin.Y, origin.Z + 4),
                new Vector(origin.X + dx * fraction, origin.Y + dy * fraction, origin.Z + 4),
                new Vector(-16, -16, 0),
                new Vector(16, 16, 50),
                pawn,
                ladderGeometry
            );
            if (!lane.DidHit() && !lane.IsAllSolid && route.Cursor.RecoverAt(mount))
            {
                route.LastProgress = now;
                route.LastIssue = -100;
                route.GroundTarget = -1;
                route.LadderRetryAfter = 0;
                route.SwimStall.Reset();
                recoveryMemory.Remove(pawn.Handle);
                target = q;
                Console.WriteLine(
                    $"[ZRNavigation] SWIM RETRY LADDER bot={route.Bot.PlayerName}; old={old + 1}; mount={mount + 1}"
                );
            }
        }
        float rise = target.Z - origin.Z;
        bool eligible =
            !pursuing
            && !climbing
            && !route.WaitingAtPoint
            && !route.Cursor.RouteLocked
            && route.Cursor.TrialFork < 0
            && route.Traversal[route.Cursor.TargetIndex].Movement == "walk"
            && rise >= 96;
        if (!eligible)
            route.SwimStall.Reset();
        bool stalled =
            eligible && route.SwimStall.Observe(now, route.Cursor.TargetIndex, origin.X, origin.Y, origin.Z);
        bool deepFall = eligible && rise >= 384 && pawn.WaterLevel >= .75f && now - route.LastProgress >= 2;
        if ((stalled || deepFall) && now >= route.NextSwimRejoin)
        {
            route.NextSwimRejoin = now + 2;
            // At most four hull probes per stalled swimmer every two seconds.
            var candidates = new List<(float Cost, int Node)>();
            for (int i = 0; i < route.Traversal.Length; i++)
            {
                if (route.Graph.Next[i].Length == 0 || route.Traversal[i].Movement != "walk")
                    continue;
                var q = route.Points[i];
                float dx = q.X - origin.X,
                    dy = q.Y - origin.Y,
                    dz = q.Z - origin.Z;
                bool entry =
                    deepFall
                    && route.Graph.Previous[i].Length == 0
                    && SwimmingSteering.LowerLane(rise, dx, dy, dz);
                // Infer a water lane from adjacent low markers, not an isolated dry ledge.
                bool lane =
                    stalled
                    && SwimmingSteering.WaterApproach(rise, dx, dy, dz)
                    && (
                        route.Graph.Next[i].Any(n => route.Points[n].Z <= origin.Z + 16)
                        || route.Graph.Previous[i].Any(n => route.Points[n].Z <= origin.Z + 16)
                    );
                if (entry || lane)
                    candidates.Add((GroundRouteRejoin.LevelCost(dx, dy, dz), i));
            }
            foreach (var candidate in candidates.OrderBy(c => c.Cost).Take(4))
            {
                int entry = candidate.Node;
                var q = route.Points[entry];
                var lane = Trace.TraceHullShape(
                    new Vector(origin.X, origin.Y, origin.Z + 4),
                    new Vector(q.X, q.Y, q.Z + 4),
                    new Vector(-16, -16, 0),
                    new Vector(16, 16, 54),
                    pawn,
                    ladderGeometry
                );
                if (lane.DidHit() || lane.IsAllSolid)
                    continue;
                Console.WriteLine(
                    $"[ZRNavigation] SWIM REJOIN bot={route.Bot.PlayerName}; old={route.Cursor.TargetIndex + 1}; entry={entry + 1}; rise={rise:F0}; traversal_success=False"
                );
                route.Cursor = new Nvm.Routes.GraphCursor(route.Graph, entry);
                route.LastProgress = now;
                route.LastIssue = -100;
                route.GroundTarget = -1;
                route.SwimStall.Reset();
                recoveryMemory.Remove(pawn.Handle);
                target = q;
                break;
            }
        }
        int index = route.Cursor.TargetIndex;
        var exits = route.Graph.Next[index];
        bool descending =
            !pursuing
            && route.Traversal[index].Movement == "walk"
            && exits.Length == 1
            && route.Traversal[exits[0]].Movement == "walk"
            && route.Traversal[exits[0]].Z < target.Z - 6;
        float gapX = target.X - origin.X,
            gapY = target.Y - origin.Y,
            gapZ = target.Z - origin.Z;
        var direction =
            !pursuing
            && !route.WaitingAtPoint
            && route.Traversal[index].LadderYaw is float face
            && SwimmingSteering.ApproachLadder(route.Graph, index, gapX * gapX + gapY * gapY, gapZ)
                ? SwimmingSteering.Mount(gapX, gapY, gapZ, face)
                : SwimmingSteering.Calculate(gapX, gapY, gapZ, descending, (pawn.Flags & 1) != 0);
        swimmingInputs[pawn.Handle] = new(route.Bot, direction, now);
        if (!swimmingLogTimes.TryGetValue(pawn.Handle, out float last) || now - last >= 5)
        {
            swimmingLogTimes[pawn.Handle] = now;
            Console.WriteLine(
                $"[ZRNavigation] SWIM bot={route.Bot.PlayerName}; point={route.Cursor.TargetIndex + 1}; water={pawn.WaterLevel:F2}; old_water={OldWaterLevel(pawn)}; descending={descending}; grounded={(pawn.Flags & 1) != 0}; up={direction.Up}; speed={pawn.AbsVelocity.Length():F1}; position={origin}; target={target}"
            );
        }
    }

    // Reuse the existing running-input writer. This only applies cached input; no point search or trace.
    private void ApplySwimming(CCSPlayerPawn pawn)
    {
        if (!swimmingInputs.TryGetValue(pawn.Handle, out var input))
            return;
        if (
            Server.CurrentTime - input.UpdatedAt > .6f
            || (pawn.Flags & 32) != 0
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
        )
        {
            RemoveSwimming(pawn);
            return;
        }
        if (pawn.Bot == null || pawn.MovementServices is not { } move)
            return;
        var d = input.Direction;
        float yaw = pawn.EyeAngles.Y * MathF.PI / 180,
            forward = d.X * MathF.Cos(yaw) + d.Y * MathF.Sin(yaw),
            left = -d.X * MathF.Sin(yaw) + d.Y * MathF.Cos(yaw);
        pawn.Bot.IsRunning = true;
        pawn.Bot.IsCrouching = d.Up < 0;
        pawn.Bot.ForwardSpeed = forward * Config.ForwardSpeed;
        pawn.Bot.LeftSpeed = left * Config.ForwardSpeed;
        move.CmdForwardMove = forward;
        move.CmdLeftMove = left;
        move.CmdUpMove = d.Up;
        ulong buttons = 0;
        if (forward > .1f)
            buttons |= 8;
        else if (forward < -.1f)
            buttons |= 16;
        if (left > .1f)
            buttons |= 512;
        else if (left < -.1f)
            buttons |= 1024;
        if (d.Up > 0)
            buttons |= 2;
        else if (d.Up < 0)
            buttons |= 4;
        pawn.Bot.ButtonFlags = (pawn.Bot.ButtonFlags & ~SwimMask) | buttons;
        move.QueuedButtonDownMask = (move.QueuedButtonDownMask & ~SwimMask) | buttons;
        move.QueuedButtonChangeMask |= SwimMask;
    }
}
