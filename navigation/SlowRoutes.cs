using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace BotNav;

public partial class BotNavPlugin
{
    private readonly Dictionary<nint, CCSPlayerPawn> slowOwned = new();

    private static void ReleaseSlow(CCSPlayerPawn pawn)
    {
        if (!pawn.IsValid || pawn.Bot is not { } bot)
            return;
        const ulong walk = 1UL << 16;
        bot.IsRunning = true;
        bot.ButtonFlags &= ~walk;
        if (pawn.MovementServices is { } move)
        {
            move.QueuedButtonDownMask &= ~walk;
            move.QueuedButtonChangeMask |= walk;
        }
    }

    private void ClearSlowGuidance()
    {
        foreach (var pawn in slowOwned.Values)
            ReleaseSlow(pawn);
        slowOwned.Clear();
    }

    private void ApplySlowInput()
    {
        const ulong walk = 1UL << 16;
        foreach (var entry in slowOwned.ToArray())
            if (
                !automaticRoutes.TryGetValue(entry.Key, out var active)
                || !active.SlowWalking
                || !entry.Value.IsValid
                || entry.Value.LifeState != 0
            )
            {
                ReleaseSlow(entry.Value);
                slowOwned.Remove(entry.Key);
            }
        foreach (var route in automaticRoutes.Values)
        {
            if (
                !route.SlowWalking
                || !route.Bot.IsValid
                || route.Bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
                || pawn.Bot is not { } bot
            )
                continue;
            slowOwned[pawn.Handle] = pawn;
            bot.IsRunning = false;
            bot.ButtonFlags |= walk;
            if (pawn.MovementServices is { } move)
            {
                move.QueuedButtonDownMask |= walk;
                move.QueuedButtonChangeMask |= walk;
            }
        }
    }
}
