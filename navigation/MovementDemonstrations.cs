using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;

namespace BotNav;

public partial class BotNavPlugin
{
    private sealed class MovementDemonstration
    {
        public required CCSPlayerController Player;
        public required string File,
            Map,
            Name;
        public required ulong Steam;
        public float Started;
        public int Excluded;
        public readonly List<object> Samples = new();
    }

    private readonly Dictionary<ulong, MovementDemonstration> movementDemonstrations = new();

    private void FinishMovementDemonstration(MovementDemonstration capture, string reason)
    {
        movementDemonstrations.Remove(capture.Steam);
        File.WriteAllText(
            capture.File,
            JsonSerializer.Serialize(
                new
                {
                    map = capture.Map,
                    player = capture.Name,
                    steamId = capture.Steam,
                    reason,
                    intervalSeconds = .05,
                    excludedSamples = capture.Excluded,
                    samples = capture.Samples,
                },
                new JsonSerializerOptions { WriteIndented = true }
            )
        );
        Console.WriteLine(
            $"[ZRMoveCapture] saved player={capture.Name}; samples={capture.Samples.Count}; reason={reason}; file={capture.File}"
        );
        if (capture.Player.IsValid)
            capture.Player.PrintToChat(
                $"[ZR Tools] Movement recording saved: {capture.Samples.Count} samples."
            );
    }

    private void StopMovementDemonstrations(string reason)
    {
        foreach (var capture in movementDemonstrations.Values.ToArray())
            FinishMovementDemonstration(capture, reason);
    }

    private void RegisterMovementDemonstrations()
    {
        foreach (string command in new[] { "css_zr_move_capture", "css_zrmovecapture" })
            AddCommand(command, "Record walking/ladder/crouch movement: start / stop / status", (p, c) =>
            {
                if (p != null && !AdminManager.PlayerHasPermissions(p, Config.AdminPermission))
                    return;
                var player = p;
                if (player == null && c.ArgCount >= 3)
                    player = Utilities
                        .GetPlayers()
                        .FirstOrDefault(a =>
                            a.IsValid
                            && !a.IsBot
                            && (
                                a.PlayerName.Equals(c.GetArg(2), StringComparison.OrdinalIgnoreCase)
                                || a.SteamID.ToString() == c.GetArg(2)
                            )
                        );
                if (player == null || player.IsBot)
                {
                    c.ReplyToCommand(
                        "Use css_zr_move_capture start|stop|status (server console: append player)."
                    );
                    return;
                }
                string action = c.ArgCount > 1 ? c.GetArg(1).ToLowerInvariant() : "status";
                if (action == "start")
                {
                    if (movementDemonstrations.ContainsKey(player.SteamID))
                    {
                        c.ReplyToCommand("[ZRMoveCapture] Already recording.");
                        return;
                    }
                    string map = System.Text.RegularExpressions.Regex.Replace(
                        Server.MapName,
                        "[^A-Za-z0-9_-]",
                        "_"
                    );
                    string folder = Path.GetFullPath(
                        Path.Combine(ModuleDirectory, "../../configs/plugins/ZRTools/movement-demonstrations")
                    );
                    Directory.CreateDirectory(folder);
                    var capture = new MovementDemonstration
                    {
                        Player = player,
                        Steam = player.SteamID,
                        Name = player.PlayerName,
                        Map = Server.MapName,
                        Started = Server.CurrentTime,
                        File = Path.Combine(
                            folder,
                            DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ")
                                + "-"
                                + map
                                + "-"
                                + player.SteamID
                                + ".json"
                        ),
                    };
                    movementDemonstrations[player.SteamID] = capture;
                    c.ReplyToCommand(
                        $"[ZRMoveCapture] Recording {player.PlayerName}; walking + ladders; 20Hz; max=180s."
                    );
                    player.PrintToChat(
                        "[ZR Tools] Ladder/movement recording ON. Show the climb, crouch exit and turn. Maximum 3 minutes; noclip is excluded."
                    );
                }
                else if (movementDemonstrations.TryGetValue(player.SteamID, out var capture))
                {
                    if (action == "stop")
                        FinishMovementDemonstration(capture, "stopped");
                    else
                        c.ReplyToCommand(
                            $"[ZRMoveCapture] Recording {capture.Name}; samples={capture.Samples.Count}; elapsed={Server.CurrentTime - capture.Started:F1}s."
                        );
                }
                else
                    c.ReplyToCommand("[ZRMoveCapture] No active recording.");
            });
        AddTimer(
            .05f,
            () =>
            {
                foreach (var capture in movementDemonstrations.Values.ToArray())
                {
                    if (
                        !capture.Player.IsValid
                        || Server.MapName != capture.Map
                        || Server.CurrentTime - capture.Started >= 180
                    )
                    {
                        FinishMovementDemonstration(capture, "ended_or_limit");
                        continue;
                    }
                    var sample = ReadJumpSample(capture.Player, true);
                    if (sample == null)
                    {
                        capture.Excluded++;
                        continue;
                    }
                    capture.Samples.Add(
                        new
                        {
                            elapsed = Server.CurrentTime - capture.Started,
                            movement = capture.Player.PlayerPawn.Value!.MoveType.ToString(),
                            sample,
                        }
                    );
                }
            },
            CounterStrikeSharp.API.Modules.Timers.TimerFlags.REPEAT
        );
        RegisterListener<Listeners.OnMapEnd>(() => StopMovementDemonstrations("map_ended"));
    }
}
