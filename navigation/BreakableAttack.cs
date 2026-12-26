using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private sealed record BreakableInput(
        CCSPlayerController Controller,
        nint Target,
        string Name,
        int Health,
        Vector Hit,
        float Sampled,
        bool HoldPosition = false,
        bool AllowUse = true,
        bool HoldAttack = true
    );

    private const ulong AttackPointUseMask = 32;
    private readonly HashSet<nint> attackPointUseHeld = new();

    private void ReleaseAttackPointUse(CCSPlayerPawn pawn)
    {
        if (!attackPointUseHeld.Remove(pawn.Handle))
            return;
        if (pawn.Bot is { } bot && pawn.MovementServices is { } move)
        {
            bot.ButtonFlags &= ~AttackPointUseMask;
            move.QueuedButtonDownMask &= ~AttackPointUseMask;
            move.QueuedButtonChangeMask |= AttackPointUseMask;
        }
    }

    private readonly Dictionary<nint, BreakableInput> breakableInputs = new();
    private readonly Dictionary<nint, float> breakableLogTimes = new();

    private void RemoveBreakable(CCSPlayerPawn pawn)
    {
        ReleaseAttackPointUse(pawn);
        if (!breakableInputs.Remove(pawn.Handle))
            return;
        if (pawn.Bot is { } bot && pawn.MovementServices is { } move)
        {
            bot.ButtonFlags &= ~AttackMask;
            move.QueuedButtonDownMask &= ~AttackMask;
            move.QueuedButtonChangeMask |= AttackMask;
            bot.LookAtSpotAttack = false;
            bot.LookAtSpotDuration = 0;
        }
        breakableLogTimes.Remove(pawn.Handle);
    }

    private void ClearBreakables()
    {
        foreach (var pair in breakableInputs.ToArray())
            if (
                pair.Value.Controller is { IsValid: true } bot
                && bot.PlayerPawn.Value is { IsValid: true } pawn
                && pawn.Handle == pair.Key
            )
                RemoveBreakable(pawn);
        breakableInputs.Clear();
        breakableLogTimes.Clear();
        attackPointRuns.Clear();
    }

    // Route and recovery timers only. Do not scan pawns in the per-tick input writer.
    private bool KnifeLaneBlocked(CCSPlayerPawn pawn, Vector origin, float dx, float dy)
    {
        foreach (var other in automaticRoutes.Values)
        {
            if (
                !other.Bot.IsValid
                || other.Bot.TeamNum != pawn.TeamNum
                || other.Bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0, AbsOrigin: { } at } mate
                || mate.Handle == pawn.Handle
            )
                continue;
            if (AttackSpacing.Blocks(dx, dy, at.X - origin.X, at.Y - origin.Y, at.Z - origin.Z))
                return true;
        }
        return false;
    }

    private void UpdateBreakableAttack(
        AutomaticRoute route,
        CCSPlayerPawn pawn,
        float now,
        bool diagnostic = false
    )
    {
        if (
            pawn.Bot == null
            || pawn.AbsOrigin is not { } o
            || (pawn.Flags & 32) != 0
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || route.LadderActive
            || route.Finished && !route.Pursuing
        )
        {
            RemoveBreakable(pawn);
            return;
        }
        var target =
            route.Pursuing && route.HasEnemyPosition
                ? new Vector(route.EnemyX, route.EnemyY, route.EnemyZ)
                : route.Points[route.Cursor.TargetIndex];
        float dx = target.X - o.X,
            dy = target.Y - o.Y,
            length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < 8)
        {
            RemoveBreakable(pawn);
            return;
        }
        dx /= length;
        dy /= length;
        CBaseEntity? obstacle = null;
        Vector? contact = null;
        foreach (float height in new[] { 40f, 20f, 64f })
        {
            if (
                height != 40
                && !diagnostic
                && !breakableInputs.ContainsKey(pawn.Handle)
                && MathF.Sqrt(
                    pawn.AbsVelocity.X * pawn.AbsVelocity.X + pawn.AbsVelocity.Y * pawn.AbsVelocity.Y
                ) > 100
            )
                break;
            var start = new Vector(o.X, o.Y, o.Z + height);
            var end = new Vector(o.X + dx * 96, o.Y + dy * 96, o.Z + height);
            // Overlapping bots can obscure the panel even for the first bot
            // in line. Trace the obstacle separately from the ally check below.
            var mask = route.Pursuing || diagnostic ? jumpCollision : ladderGeometry;
            var trace = Trace.TraceEndShape(start, end, pawn, mask);
            var raw = trace.HitEntity();
            CBaseEntity? hit = raw.IsValid ? raw.As<CBaseEntity>() : null;
            if (diagnostic)
                Console.WriteLine(
                    $"[ZRNavigation] OBSTACLE bot={route.Bot.PlayerName}; point={route.Cursor.TargetIndex + 1}; height={height}; hit={trace.DidHit()}; entity={(hit is { IsValid: true } ? hit.DesignerName : "world/none")}; name={(hit is { IsValid: true } ? hit.Entity?.Name : "")}; health={(hit is { IsValid: true } ? hit.Health : 0)}; damageable={(hit is { IsValid: true } && hit.TakesDamage)}; contact={trace.EndPos}"
                );
            if (
                !trace.DidHit()
                || trace.IsAllSolid
                || hit is not { IsValid: true }
                || !BreakableObstacle.Eligible(hit.DesignerName, hit.Health, hit.TakesDamage)
            )
                continue;
            obstacle = hit;
            contact = new Vector(trace.EndPos.X, trace.EndPos.Y, trace.EndPos.Z);
            break;
        }
        if (
            obstacle == null
            || contact == null
            || KnifeLaneBlocked(pawn, o, contact.X - o.X, contact.Y - o.Y)
            || !ObstacleKnifePulse.IsKnife(ActiveKnifeWeaponName(pawn))
        )
        {
            RemoveBreakable(pawn);
            return;
        }
        if (jumpSequences.Remove(pawn.Handle, out var jump))
            ClearJumpSequence(pawn, jump);
        bool changed =
            !breakableInputs.TryGetValue(pawn.Handle, out var previous) || previous.Target != obstacle.Handle;
        breakableInputs[pawn.Handle] = new(
            route.Bot,
            obstacle.Handle,
            obstacle.DesignerName,
            obstacle.Health,
            contact,
            now
        );
        if (changed || !breakableLogTimes.TryGetValue(pawn.Handle, out float last) || now - last >= 3)
        {
            breakableLogTimes[pawn.Handle] = now;
            Console.WriteLine(
                $"[ZRNavigation] BREAKABLE ATTACK bot={route.Bot.PlayerName}; entity={obstacle.DesignerName}; name={obstacle.Entity?.Name}; health={obstacle.Health}; point={route.Cursor.TargetIndex + 1}; hold_primary=True; contact={contact}"
            );
        }
    }

    // Cached input only; obstacle tracing and damageability checks run on the 250 ms route timer.
    private void ApplyBreakableAttack(CCSPlayerPawn pawn)
    {
        ReleaseAttackPointUse(pawn);
        if (!breakableInputs.TryGetValue(pawn.Handle, out var input))
            return;
        if (
            !BreakableObstacle.Fresh(Server.CurrentTime, input.Sampled)
            || (pawn.Flags & 32) != 0
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || !ObstacleKnifePulse.IsKnife(ActiveKnifeWeaponName(pawn))
        )
        {
            RemoveBreakable(pawn);
            return;
        }
        if (pawn.Bot is not { } bot || pawn.MovementServices is not { } move || pawn.AbsOrigin is not { } o)
            return;
        var point = input.Hit;
        float dx = point.X - o.X,
            dy = point.Y - o.Y,
            dz = point.Z - o.Z - pawn.ViewOffset.Z,
            distance = MathF.Sqrt(dx * dx + dy * dy);
        float yaw = MathF.Atan2(dy, dx) * 180 / MathF.PI,
            pitch = -MathF.Atan2(dz, MathF.Max(distance, 1)) * 180 / MathF.PI,
            now = Server.CurrentTime;
        bot.LookPitch = pitch;
        bot.LookYaw = yaw;
        bot.InhibitLookAroundTimestamp = now + 1;
        bot.LookAtSpot.X = point.X;
        bot.LookAtSpot.Y = point.Y;
        bot.LookAtSpot.Z = point.Z;
        bot.LookAtSpotTimestamp = now;
        bot.LookAtSpotDuration = .4f;
        bot.LookAtSpotClearIfClose = false;
        bot.LookAtSpotAttack = false;
        pawn.EyeAngles.X = pitch;
        pawn.EyeAngles.Y = yaw;
        pawn.V_angle.X = pitch;
        pawn.V_angle.Y = yaw;
        if (!swimmingInputs.ContainsKey(pawn.Handle))
        {
            float forward = !input.HoldPosition && BreakableObstacle.Forward(distance) ? 1 : 0;
            bot.IsRunning = true;
            bot.IsCrouching = false;
            bot.ForwardSpeed = forward * Config.ForwardSpeed;
            bot.LeftSpeed = 0;
            move.CmdForwardMove = forward;
            move.CmdLeftMove = 0;
            ulong mask = MoveMask | DuckMask | JumpMask,
                pressed = forward > 0 ? 8UL : 0;
            bot.ButtonFlags = (bot.ButtonFlags & ~mask) | pressed;
            move.QueuedButtonDownMask = (move.QueuedButtonDownMask & ~mask) | pressed;
            move.QueuedButtonChangeMask |= mask;
        }
        if (
            input.AllowUse
            && input.HoldPosition
            && attackPointRuns.TryGetValue(pawn.Handle, out var run)
            && run.Cycle.TryUse()
        )
        {
            run.DoorUseSent = true;
            bot.ButtonFlags |= AttackPointUseMask;
            move.QueuedButtonDownMask |= AttackPointUseMask;
            move.QueuedButtonChangeMask |= AttackPointUseMask;
            attackPointUseHeld.Add(pawn.Handle);
            Console.WriteLine(
                $"[ZRNavigation] ATTACK USE bot={input.Controller.PlayerName}; point={run.Node + 1}; target={input.Name}; once_per_batch=True"
            );
        }
        if (input.HoldAttack)
        {
            bot.ButtonFlags |= AttackMask;
            move.QueuedButtonDownMask |= AttackMask;
        }
        else
        {
            bot.ButtonFlags &= ~AttackMask;
            move.QueuedButtonDownMask &= ~AttackMask;
        }
        move.QueuedButtonChangeMask |= AttackMask;
    }

    private float lastBreakableDamageLog = -100;

    private void RegisterBreakableDiagnostics()
    {
        AddCommand("css_zr_bot_attack_status", "Report attack-point batches and reserved positions", (p, c) =>
        {
            if (p != null && !AdminManager.PlayerHasPermissions(p, Config.AdminPermission))
                return;
            c.ReplyToCommand($"[ZRNavigation] Attack-point bots: {attackPointRuns.Count}");
            foreach (var run in attackPointRuns.Values)
                c.ReplyToCommand(
                    $"[ZRNavigation] attack_bot={run.Route.Bot.PlayerName}; point={run.Node + 1}; next={run.Next + 1}; slot={run.SlotNumber}; phase={run.Cycle.Phase}; swings={run.Cycle.Swings}; door={run.DoorState}; gate_wait={run.WaitingGate}; details={run.LastTrace}; group_points={string.Join(',', run.Route.Graph.AttackGroups[run.Node].Select(n => n + 1))}"
                );
        });
        RegisterListener<Listeners.OnEntityTakeDamagePre>(
            (entity, info) =>
            {
                if (
                    info.Attacker.Value is { IsValid: true } attacker
                    && breakableInputs.TryGetValue(attacker.Handle, out var input)
                    && input.Target == entity.Handle
                    && Server.CurrentTime - lastBreakableDamageLog >= 1
                )
                {
                    lastBreakableDamageLog = Server.CurrentTime;
                    Console.WriteLine(
                        $"[ZRNavigation] BREAKABLE HIT bot={input.Controller.PlayerName}; damage={info.Damage:F1}; type={info.BitsDamageType}; target={entity.DesignerName}"
                    );
                }
                return HookResult.Continue;
            }
        );
        AddCommand("css_zr_bot_obstacle", "Read nearby bot path obstacle diagnostics", (p, c) =>
        {
            if (p != null && !AdminManager.PlayerHasPermissions(p, Config.AdminPermission))
                return;
            foreach (var route in automaticRoutes.Values)
                if (
                    route.Bot is { IsValid: true } bot
                    && bot.PlayerPawn.Value is { IsValid: true, LifeState: 0 } pawn
                )
                {
                    UpdateBreakableAttack(route, pawn, Server.CurrentTime, true);
                    Console.WriteLine(
                        $"[ZRNavigation] ATTACK INPUT bot={bot.PlayerName}; weapon={ActiveKnifeWeaponName(pawn)}; bot_buttons={pawn.Bot?.ButtonFlags}; queued_down={pawn.MovementServices?.QueuedButtonDownMask}; queued_changed={pawn.MovementServices?.QueuedButtonChangeMask}; eye={pawn.EyeAngles}"
                    );
                }
            c.ReplyToCommand($"[ZRNavigation] Active breakable attacks: {breakableInputs.Count}");
        });
    }
}
