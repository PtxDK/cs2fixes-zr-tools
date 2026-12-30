using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace BotNav;

public partial class BotNavPlugin
{
    private readonly Dictionary<nint, StuckBotWatch> stuckBotWatches = new();
    private readonly Dictionary<nint, float> productiveBotAttacks = new();

    private void ClearStuckWatches()
    {
        stuckBotWatches.Clear();
        productiveBotAttacks.Clear();
    }

    private void RegisterIdleRespawnRecovery()
    {
        RegisterListener<Listeners.OnMapStart>(_ => ClearStuckWatches());
        RegisterListener<Listeners.OnMapEnd>(ClearStuckWatches);
        RegisterEventHandler<EventPlayerSpawn>(
            (e, i) =>
            {
                if (e.Userid is { } p)
                {
                    stuckBotWatches.Remove(p.Handle);
                    if (p.PlayerPawn.Value is { } pawn)
                        productiveBotAttacks.Remove(pawn.Handle);
                }
                return HookResult.Continue;
            }
        );
        // Productive means an observed health reduction/removal, not merely holding the knife button.
        RegisterListener<Listeners.OnEntityTakeDamagePre>(
            (entity, info) =>
            {
                if (
                    info.Damage <= 0
                    || entity.Health <= 0
                    || !entity.TakesDamage
                    || info.Attacker.Value is not { IsValid: true } attacker
                    || !automaticRoutes.ContainsKey(attacker.Handle)
                )
                    return HookResult.Continue;
                int health = entity.Health;
                var handle = attacker.Handle;
                var target = entity;
                Server.NextWorldUpdate(() =>
                {
                    if (!target.IsValid || target.Health < health)
                        productiveBotAttacks[handle] = Server.CurrentTime;
                });
                return HookResult.Continue;
            }
        );
        AddTimer(
            .5f,
            () =>
            {
                var live = new HashSet<nint>();
                float now = Server.CurrentTime;
                foreach (var controller in Utilities.GetPlayers().Where(p => p.IsValid && p.IsBot))
                {
                    live.Add(controller.Handle);
                    if (!stuckBotWatches.TryGetValue(controller.Handle, out var watch))
                        stuckBotWatches[controller.Handle] = watch = new();
                    var pawn = controller.PlayerPawn.Value;
                    var o = pawn is { IsValid: true } ? pawn.AbsOrigin : null;
                    bool active = automaticRoutes.TryGetValue(pawn?.Handle ?? 0, out var route);
                    bool eligible =
                        !automaticMapEnding
                        && Config.EnableAutomaticSavedRoutes
                        && controller.TeamNum == 2
                        && pawn is { IsValid: true, LifeState: 0 }
                        && pawn.Bot != null
                        && o != null
                        && active
                        && (!route!.Finished || attackPointRuns.ContainsKey(pawn.Handle));
                    bool queued =
                        pawn != null
                        && attackPointRuns.TryGetValue(pawn.Handle, out var run)
                        && (
                            run.SlotNumber < 0
                            || run.WaitingGate && run.Cycle.Phase == Nvm.Routes.AttackPhase.WaitInteraction
                        );
                    queued |= active && (route!.WaitingAtPoint || Server.CurrentTime < route.DockHeldUntil);
                    bool productive =
                        pawn != null
                        && productiveBotAttacks.TryGetValue(pawn.Handle, out float last)
                        && now - last <= 2;
                    if (
                        watch.Observe(
                            now,
                            eligible,
                            productive,
                            queued,
                            o?.X ?? 0,
                            o?.Y ?? 0,
                            o?.Z ?? 0,
                            pawn != null
                                && (
                                    (pawn.Flags & 1) != 0
                                    || pawn.MoveType == MoveType_t.MOVETYPE_LADDER
                                    || pawn.WaterLevel > 0
                                )
                        ) && controller.UserId is int id
                    )
                    {
                        if (
                            StuckBotWatch.ReportOnly(
                                soloTrial != null,
                                trialRoute != null,
                                AppDomain.CurrentDomain.GetData("Nvm.ZRTools.CTActor") != null
                            )
                        )
                        {
                            Console.WriteLine(
                                $"[ZRNavigation] TEST STALL bot={controller.PlayerName}; point={route!.Cursor.TargetIndex + 1}; stationary_seconds=20; position={o}"
                            );
                            continue;
                        }
                        Console.WriteLine(
                            $"[ZRNavigation] STUCK KILL REQUEST bot={controller.PlayerName}; userid={id}; stationary_seconds=20; productive_attack=False; queued=False; position={o}"
                        );
                        Server.ExecuteCommand($"css_zr_bot_stuck_recover {id}");
                    }
                }
                foreach (var key in stuckBotWatches.Keys.Where(k => !live.Contains(k)).ToArray())
                    stuckBotWatches.Remove(key);
                foreach (
                    var key in productiveBotAttacks
                        .Keys.Where(k =>
                            !Utilities.GetPlayers().Any(b => b.IsBot && b.PlayerPawn.Value?.Handle == k)
                        )
                        .ToArray()
                )
                    productiveBotAttacks.Remove(key);
            },
            CounterStrikeSharp.API.Modules.Timers.TimerFlags.REPEAT
        );
        AddCommand("css_zr_bot_stuck_status", "Server console stuck watchdog status", (p, c) =>
        {
            if (p != null)
                return;
            foreach (var b in Utilities.GetPlayers().Where(b => b.IsBot && b.IsValid))
                if (stuckBotWatches.TryGetValue(b.Handle, out var watch))
                    c.ReplyToCommand(
                        $"[ZRNavigation] stuck_bot={b.PlayerName}; seconds={watch.Seconds:F1}; team={b.TeamNum}"
                    );
        });
    }
}
