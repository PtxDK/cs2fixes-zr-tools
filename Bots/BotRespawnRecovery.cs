using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private readonly Dictionary<nint, (float Last, int Count)> botRespawnAttempts = new();
    private int stuckRecoveryEpoch;
    private readonly Dictionary<nint, float> lastStuckKill = new();

    private void RegisterBotRespawnRecovery()
    {
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            stuckRecoveryEpoch++;
            lastStuckKill.Clear();
        });
        RegisterListener<Listeners.OnMapEnd>(() =>
        {
            stuckRecoveryEpoch++;
            lastStuckKill.Clear();
        });
        RegisterEventHandler<EventRoundStart>(
            (e, i) =>
            {
                stuckRecoveryEpoch++;
                lastStuckKill.Clear();
                return HookResult.Continue;
            }
        );
        AddCommand(
            "css_zr_bot_stuck_recover",
            "Internal bot-only 20-second stuck kill/respawn bridge",
            (p, c) =>
            {
                if (
                    p != null
                    || !ready
                    || awaitingInitialInfection
                    || trial != null
                    || ctArmed
                    || AppDomain.CurrentDomain.GetData("Nvm.ZRTools.SoloTrial") is true
                    || c.ArgCount != 2
                    || !int.TryParse(c.GetArg(1), out int id)
                )
                    return;
                var bot = Utilities
                    .GetPlayers()
                    .FirstOrDefault(b =>
                        b.IsValid
                        && b.IsBot
                        && b.UserId == id
                        && b.TeamNum == 2
                        && b.PlayerPawn.Value is { IsValid: true, LifeState: 0 }
                    );
                if (
                    bot == null
                    || lastStuckKill.TryGetValue(bot.Handle, out var last) && Server.CurrentTime - last < 20
                )
                    return;
                lastStuckKill[bot.Handle] = Server.CurrentTime;
                int epoch = stuckRecoveryEpoch;
                string map = Server.MapName;
                Console.WriteLine(
                    $"[ZRBotRespawn] STUCK KILL bot={bot.PlayerName}; userid={id}; position={bot.PlayerPawn.Value!.AbsOrigin}"
                );
                debugWinGuard.Run(() => bot.PlayerPawn.Value!.CommitSuicide(false, true));
                // Prefer native ZR respawn. Only recover if it leaves this same bot dead.
                AddTimer(
                    6,
                    () =>
                    {
                        if (
                            epoch != stuckRecoveryEpoch
                            || map != Server.MapName
                            || !ready
                            || awaitingInitialInfection
                            || !bot.IsValid
                            || !bot.IsBot
                            || bot.UserId != id
                            || bot.TeamNum != 2
                            || bot.PlayerPawn.Value is not { IsValid: true } pawn
                            || pawn.LifeState == 0
                        )
                            return;
                        Console.WriteLine(
                            $"[ZRBotRespawn] STUCK RESPAWN FALLBACK bot={bot.PlayerName}; userid={id}"
                        );
                        debugWinGuard.Run(() => bot.Respawn());
                    },
                    CounterStrikeSharp.API.Modules.Timers.TimerFlags.STOP_ON_MAPCHANGE
                );
            }
        );
        RegisterListener<Listeners.OnMapStart>(_ => botRespawnAttempts.Clear());
        RegisterListener<Listeners.OnMapEnd>(() => botRespawnAttempts.Clear());
        RegisterEventHandler<EventRoundStart>(
            (e, i) =>
            {
                botRespawnAttempts.Clear();
                return HookResult.Continue;
            }
        );
        // Internal navigation bridge. Only the server console can call it; never accept human targets.
        AddCommand("css_zr_bot_respawn", "Internal guarded bot-only idle recovery", (p, c) =>
        {
            if (p != null)
                return;
            if (
                !ready
                || awaitingInitialInfection
                || c.ArgCount != 2
                || !int.TryParse(c.GetArg(1), out int id)
            )
                return;
            var bot = Utilities
                .GetPlayers()
                .FirstOrDefault(b =>
                    b.IsValid
                    && b.IsBot
                    && b.UserId == id
                    && b.TeamNum == 2
                    && b.PlayerPawn.Value is { IsValid: true, LifeState: 0 }
                );
            if (bot == null)
                return;
            if (
                botRespawnAttempts.TryGetValue(bot.Handle, out var prior)
                && (Server.CurrentTime - prior.Last < 60 || prior.Count >= 2)
            )
                return;
            botRespawnAttempts[bot.Handle] = (Server.CurrentTime, prior.Count + 1);
            Console.WriteLine(
                $"[ZRBotRespawn] RECOVER bot={bot.PlayerName}; userid={id}; attempt={prior.Count + 1}; position={bot.PlayerPawn.Value!.AbsOrigin}"
            );
            // Direct Respawn has no suicide/death step. The existing scoped guard also covers synchronous ZR spawn infection.
            debugWinGuard.Run(() => bot.Respawn());
        });
    }
}
