using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace BotNav;

public partial class BotNavPlugin
{
    private void ApplyRunningAndCombat()
    {
        if (!Config.ForceBotRunning && swimmingInputs.Count == 0 && breakableInputs.Count == 0)
            return;
        const ulong walk = 1UL << 16;
        foreach (var bot in Utilities.GetPlayers().Where(p => p.IsBot && p.TeamNum is 2 or 3))
        {
            if (bot.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn || pawn.Bot == null)
                continue;
            if (Config.ForceBotRunning)
            {
                pawn.Bot.IsRunning = true;
                pawn.Bot.ButtonFlags &= ~walk;
                if (pawn.MovementServices is { } move)
                {
                    move.QueuedButtonDownMask &= ~walk;
                    move.QueuedButtonChangeMask |= walk;
                }
            }
            ApplySwimming(pawn);
            ApplyBreakableAttack(pawn);
        }
    }
}
