using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private readonly HashSet<nint> manualBots = new();
    private bool? originalBotJoinAfterPlayer;

    private void AllowSpectatorBotJoining()
    {
        var setting = ConVar<bool>.Find("bot_join_after_player");
        if (setting == null)
            return;
        originalBotJoinAfterPlayer ??= setting.Value;
        setting.Value = false;
    }

    private void RestoreBotJoining()
    {
        if (
            originalBotJoinAfterPlayer.HasValue
            && ConVar<bool>.Find("bot_join_after_player") is { } setting
            && !setting.Value
        )
            setting.Value = originalBotJoinAfterPlayer.Value;
        originalBotJoinAfterPlayer = null;
    }

    private void ResetManualBots()
    {
        manualBots.Clear();
        RestoreBotJoining();
    }

    private void PruneManualBots()
    {
        var live = Utilities.GetPlayers().Where(p => p.IsValid && p.IsBot).Select(p => p.Handle).ToHashSet();
        manualBots.RemoveWhere(handle => !live.Contains(handle));
        if (manualBots.Count == 0 && !spawningBot)
            RestoreBotJoining();
    }

    private void RemoveUnattendedManualBots()
    {
        int count = manualBots.Count;
        foreach (
            var bot in Utilities.GetPlayers().Where(p => p.IsBot && manualBots.Contains(p.Handle)).ToArray()
        )
            if (bot.UserId is int id)
                Server.ExecuteCommand($"kickid {id}");
        ResetManualBots();
        if (!autoBotsEnabled && ConVar<int>.Find("bot_quota") is { } quota)
            quota.Value = Math.Max(0, quota.Value - count);
    }

    private int DesiredBotTarget(int humans, int? adjustment = null) =>
        AutoBotPopulation.WithManual(
            humans,
            manualBots.Count,
            Config.AutoBotsPerPlayer,
            Config.AutoBotsOffset,
            Config.AutoBotsMinimum,
            Config.AutoBotsMaximum,
            Config.AutoBotsTotalPopulationLimit,
            autoBotsEnabled,
            adjustment ?? botAdjustment
        );
}
