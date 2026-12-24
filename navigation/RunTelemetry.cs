using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace BotNav;

public partial class BotNavPlugin
{
    private void RegisterRunTelemetry()
    {
        AddCommand("css_zr_run_snapshot", "Server console autonomous route experiment snapshot", (p, c) =>
        {
            if (p != null)
                return;
            var bots = Utilities
                .GetPlayers()
                .Where(b => b.IsValid && b.IsBot)
                .Select(b =>
                {
                    var pawn = b.PlayerPawn.Value;
                    var o = pawn is { IsValid: true } ? pawn.AbsOrigin : null;
                    automaticRoutes.TryGetValue(pawn?.Handle ?? 0, out var route);
                    attackPointRuns.TryGetValue(pawn?.Handle ?? 0, out var attack);
                    return new
                    {
                        userid = b.UserId,
                        name = b.PlayerName,
                        team = b.TeamNum,
                        alive = pawn is { IsValid: true, LifeState: 0 },
                        pos = o == null ? null : new[] { o.X, o.Y, o.Z },
                        velocity = pawn is { IsValid: true } ? pawn.AbsVelocity.Length() : 0,
                        move = pawn is { IsValid: true } ? pawn.MoveType.ToString() : "none",
                        duck = pawn?.Bot?.IsCrouching ?? false,
                        target = route == null ? 0 : route.Cursor.TargetIndex + 1,
                        progress = route == null ? 0 : route.Cursor.ProgressTarget + 1,
                        movement = route == null
                            ? "none"
                            : route.Traversal[route.Cursor.TargetIndex].Movement,
                        finished = route?.Finished ?? false,
                        pursuing = route?.Pursuing ?? false,
                        ladder = route?.LadderActive ?? false,
                        ladderExit = route?.LadderExiting ?? false,
                        recoveryWait = route?.RecoveryWaiting ?? false,
                        attackPoint = attack == null ? 0 : attack.Node + 1,
                        attackPhase = attack?.Cycle.Phase.ToString(),
                        swings = attack?.Cycle.Swings ?? 0,
                        gateWait = attack?.WaitingGate ?? false,
                        door = attack?.DoorState,
                        queued = attack != null && attack.SlotNumber < 0,
                        cornerSteering = cornerInputs.ContainsKey(pawn?.Handle ?? 0),
                    };
                })
                .ToArray();
            foreach (var bot in bots)
                c.ReplyToCommand(
                    "[ZRRunSnapshot] "
                        + JsonSerializer.Serialize(
                            new
                            {
                                utc = DateTime.UtcNow,
                                gameTime = Server.CurrentTime,
                                map = Server.MapName,
                                bots = new[] { bot },
                            }
                        )
                );
        });
    }
}
