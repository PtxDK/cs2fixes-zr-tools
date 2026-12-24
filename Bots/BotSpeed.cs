using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Timers;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private const float BotMovementMultiplier = 1.1f;

    private void RegisterBotSpeed()
    {
        // Bounded polling also picks up new pawns and the end of damage slowdowns.
        // Never multiply the current value: repeated reconciliation must not compound.
        AddTimer(
            .5f,
            () =>
            {
                foreach (var bot in Utilities.GetPlayers().Where(p => p.IsBot && p.TeamNum is 2 or 3))
                    if (
                        bot.PlayerPawn.Value is { IsValid: true, LifeState: 0 } pawn
                        && pawn.VelocityModifier == 1f
                    )
                    {
                        pawn.VelocityModifier = BotMovementMultiplier;
                        Utilities.SetStateChanged(pawn, "CCSPlayerPawn", "m_flVelocityModifier");
                    }
            },
            TimerFlags.REPEAT
        );
        AddCommand("css_zr_bot_speed_status", "Report bot movement multipliers", (p, c) =>
        {
            if (p != null && !CanManage(p))
                return;
            foreach (var bot in Utilities.GetPlayers().Where(b => b.IsBot))
                if (bot.PlayerPawn.Value is { IsValid: true } pawn)
                    c.ReplyToCommand(
                        $"[ZRTools] bot={bot.PlayerName}; speed_multiplier={pawn.VelocityModifier:F3}; target={BotMovementMultiplier:F1}; speed_xy={MathF.Sqrt(pawn.AbsVelocity.X * pawn.AbsVelocity.X + pawn.AbsVelocity.Y * pawn.AbsVelocity.Y):F1}"
                    );
        });
    }

    private void RestoreBotSpeed()
    {
        foreach (var bot in Utilities.GetPlayers().Where(p => p.IsBot))
            if (
                bot.PlayerPawn.Value is { IsValid: true } pawn
                && pawn.VelocityModifier == BotMovementMultiplier
            )
            {
                pawn.VelocityModifier = 1f;
                Utilities.SetStateChanged(pawn, "CCSPlayerPawn", "m_flVelocityModifier");
            }
    }
}
