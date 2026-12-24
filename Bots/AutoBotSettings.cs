using System.Globalization;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private void RegisterAutoBotSettings()
    {
        foreach (string key in new[] { "per_player", "offset", "min", "max", "population_cap" })
        foreach (
            string name in new[]
            {
                "zr_auto_bots_" + key,
                "css_zr_auto_bots_" + key,
                "css_zrautobots" + key.Replace("_", ""),
            }
        )
        {
            string setting = key;
            AddCommand(name, "Configure automatic bots: optional numeric value", (p, c) =>
                AutoBotSetting(p, c, setting)
            );
        }
    }

    private void AutoBotSetting(CCSPlayerController? player, CommandInfo info, string key)
    {
        if (player != null && !CanManage(player))
        {
            info.ReplyToCommand(ChatText.Error("You do not have permission to change auto bots."));
            return;
        }
        double value = key switch
        {
            "per_player" => Config.AutoBotsPerPlayer,
            "offset" => Config.AutoBotsOffset,
            "min" => Config.AutoBotsMinimum,
            "population_cap" => Config.AutoBotsTotalPopulationLimit,
            _ => Config.AutoBotsMaximum,
        };
        if (
            info.ArgCount > 2
            || info.ArgCount == 2
                && (
                    !double.TryParse(
                        info.GetArg(1),
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out value
                    )
                    || !double.IsFinite(value)
                    || key != "per_player" && value != Math.Truncate(value)
                    || value < (key == "offset" ? -64 : 0)
                    || value > 64
                )
        )
        {
            info.ReplyToCommand(
                (player == null ? "" : ChatText.AdminPrefix)
                    + $"Usage: zr_auto_bots_{key} [value]; range={(key == "offset" ? "-64..64" : "0..64")}; {(key == "per_player" ? "fractions allowed" : "integer only")}"
            );
            return;
        }
        if (info.ArgCount == 2)
        {
            switch (key)
            {
                case "per_player":
                    Config.AutoBotsPerPlayer = value;
                    break;
                case "offset":
                    Config.AutoBotsOffset = (int)value;
                    break;
                case "min":
                    Config.AutoBotsMinimum = (int)value;
                    break;
                case "max":
                    Config.AutoBotsMaximum = (int)value;
                    break;
                case "population_cap":
                    Config.AutoBotsTotalPopulationLimit = (int)value;
                    break;
            }
            lastAutoHumans = lastAutoTarget = -1;
            ReconcileAutoBots();
        }
        info.ReplyToCommand(
            (player == null ? "[ZRTools] " : ChatText.AdminPrefix)
                + $"zr_auto_bots_{key}={value.ToString(CultureInfo.InvariantCulture)}; formula=ceil(players*{Config.AutoBotsPerPlayer.ToString(CultureInfo.InvariantCulture)}+{Config.AutoBotsOffset}), min={Config.AutoBotsMinimum}, max={(Config.AutoBotsMaximum == 0 ? "unlimited" : Config.AutoBotsMaximum.ToString())}; total limit={(Config.AutoBotsTotalPopulationLimit == 0 ? "unlimited" : Config.AutoBotsTotalPopulationLimit.ToString())}; manual extras are uncapped; target={DesiredBotTarget(AutoHumanCount())}"
        );
    }
}
