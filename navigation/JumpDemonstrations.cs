using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private sealed record JumpSample(
        float Time,
        int Tick,
        float X,
        float Y,
        float Z,
        float Vx,
        float Vy,
        float Vz,
        float Pitch,
        float Yaw,
        ulong Buttons,
        float Duck,
        bool Grounded
    );

    private sealed class JumpTrial
    {
        public required int Number;
        public required JumpSample Takeoff;
        public required JumpObservation Window;
        public readonly List<JumpSample> Samples = new();
    }

    private sealed class JumpDemonstration
    {
        public required CCSPlayerController Player;
        public required string Directory,
            Map,
            Name;
        public required ulong SteamId;
        public required DateTime Started;
        public int Completed,
            Attempts;
        public JumpTrial? Trial;
        public readonly Queue<JumpSample> Before = new();
    }

    private readonly Dictionary<ulong, JumpDemonstration> jumpDemonstrations = new();

    private static JumpSample? ReadJumpSample(CCSPlayerController player, bool includeLadder = false)
    {
        if (
            !player.IsValid
            || player.IsBot
            || player.PlayerPawn.Value is not { IsValid: true, LifeState: 0 } pawn
            || pawn.AbsOrigin is not { } p
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
                && !(includeLadder && pawn.MoveType == MoveType_t.MOVETYPE_LADDER)
        )
            return null;
        var v = pawn.AbsVelocity;
        return new(
            Server.CurrentTime,
            Server.TickCount,
            p.X,
            p.Y,
            p.Z,
            v.X,
            v.Y,
            v.Z,
            pawn.EyeAngles.X,
            pawn.EyeAngles.Y,
            (ulong)player.Buttons,
            pawn.MovementServices?.As<CCSPlayer_MovementServices>().DuckAmount ?? 0,
            (pawn.Flags & 1) != 0
        );
    }

    private void WriteJumpIndex(JumpDemonstration session, string status)
    {
        File.WriteAllText(
            Path.Combine(session.Directory, "session.json"),
            JsonSerializer.Serialize(
                new
                {
                    map = session.Map,
                    player = session.Name,
                    steamId = session.SteamId,
                    startedUtc = session.Started,
                    updatedUtc = DateTime.UtcNow,
                    target = 10,
                    completed = session.Completed,
                    attempts = session.Attempts,
                    status,
                    sampleIntervalSeconds = .05,
                },
                new JsonSerializerOptions { WriteIndented = true }
            )
        );
    }

    private void FinishJumpTrial(JumpDemonstration session, string reason, bool counts = true)
    {
        if (session.Trial is not { } trial)
            return;
        session.Trial = null;
        if (counts)
            session.Completed++;
        var last = trial.Samples.Count > 0 ? trial.Samples[^1] : trial.Takeoff;
        float peak = trial.Samples.Count > 0 ? trial.Samples.Max(s => s.Z) : trial.Takeoff.Z;
        string filename = counts ? $"trial-{session.Completed:D2}.json" : $"ignored-{trial.Number:D3}.json";
        File.WriteAllText(
            Path.Combine(session.Directory, filename),
            JsonSerializer.Serialize(
                new
                {
                    map = session.Map,
                    attempt = trial.Number,
                    trial = counts ? session.Completed : 0,
                    reason,
                    validDemonstration = counts,
                    takeoff = trial.Takeoff,
                    landingTime = trial.Window.LandedAt,
                    ending = last,
                    heightGain = last.Z - trial.Takeoff.Z,
                    peakHeight = peak - trial.Takeoff.Z,
                    samples = trial.Samples,
                },
                new JsonSerializerOptions { WriteIndented = true }
            )
        );
        WriteJumpIndex(session, session.Completed >= 10 ? "complete" : "recording");
        Console.WriteLine(
            $"[ZRJumpCapture] player={session.Name}; captured={session.Completed}/10; reason={reason}; height_gain={last.Z - trial.Takeoff.Z:F1}; peak={peak - trial.Takeoff.Z:F1}; file={filename}"
        );
        if (session.Player.IsValid && counts)
            session.Player.PrintToChat(
                $"[ZR Tools] Jump captured {session.Completed}/10: {reason}, landing height {last.Z - trial.Takeoff.Z:+0.0;-0.0;0.0}."
            );
        if (session.Completed >= 10)
        {
            jumpDemonstrations.Remove(session.SteamId);
            if (session.Player.IsValid)
                session.Player.PrintToChat(
                    "[ZR Tools] All 10 jumps saved. Recording stopped; ready for analysis."
                );
        }
    }

    private void StopJumpDemonstrations(string reason)
    {
        foreach (var session in jumpDemonstrations.Values.ToArray())
        {
            FinishJumpTrial(session, reason, false);
            WriteJumpIndex(session, reason);
        }
        jumpDemonstrations.Clear();
    }

    private void RegisterJumpDemonstrations()
    {
        foreach (string command in new[] { "css_zr_jump_capture", "css_zrjumpcapture" })
            AddCommand(command, "Record 10 human box jumps: start / status / stop", (player, info) =>
            {
                var p = player;
                if (p == null && info.ArgCount >= 3)
                {
                    string name = info.GetArg(2);
                    p = Utilities
                        .GetPlayers()
                        .FirstOrDefault(p =>
                            p.IsValid
                            && !p.IsBot
                            && (
                                p.PlayerName.Equals(name, StringComparison.OrdinalIgnoreCase)
                                || p.SteamID.ToString() == name
                            )
                        );
                }
                if (
                    p == null
                    || p.IsBot
                    || player != null && !AdminManager.PlayerHasPermissions(player, Config.AdminPermission)
                )
                {
                    info.ReplyToCommand(
                        "Use css_zr_jump_capture start|status|stop (server console: append player name)."
                    );
                    return;
                }
                string action = info.ArgCount > 1 ? info.GetArg(1).ToLowerInvariant() : "status";
                var diagnostic = ReadJumpSample(p);
                Console.WriteLine(
                    $"[ZRJumpCapture] status player={p.PlayerName}; physical_sample={diagnostic != null}; move={p.PlayerPawn.Value?.MoveType}; alive={p.PlayerPawn.Value?.LifeState}; grounded={diagnostic?.Grounded}; buffered={(jumpDemonstrations.TryGetValue(p.SteamID, out var active) ? active.Before.Count : 0)}"
                );
                if (action == "start")
                {
                    if (jumpDemonstrations.ContainsKey(p.SteamID))
                    {
                        p.PrintToChat("[ZR Tools] Jump recording already active; use status or stop.");
                        return;
                    }
                    string map = System.Text.RegularExpressions.Regex.Replace(
                        Server.MapName,
                        "[^A-Za-z0-9_-]",
                        "_"
                    );
                    string folder = Path.GetFullPath(
                        Path.Combine(
                            ModuleDirectory,
                            "../../configs/plugins/ZRTools/jump-demonstrations",
                            DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ") + "-" + map + "-" + p.SteamID
                        )
                    );
                    Directory.CreateDirectory(folder);
                    var session = new JumpDemonstration
                    {
                        Player = p,
                        Directory = folder,
                        Map = Server.MapName,
                        Name = p.PlayerName,
                        SteamId = p.SteamID,
                        Started = DateTime.UtcNow,
                    };
                    jumpDemonstrations[p.SteamID] = session;
                    WriteJumpIndex(session, "recording");
                    p.PrintToChat(
                        "[ZR Tools] Armed for 10 physical jumps. Noclip/spectator travel is ignored. Walk, jump and crouch normally; each landing is saved automatically."
                    );
                }
                else if (jumpDemonstrations.TryGetValue(p.SteamID, out var session))
                {
                    if (action == "stop")
                    {
                        FinishJumpTrial(session, "stopped", false);
                        WriteJumpIndex(session, "stopped");
                        jumpDemonstrations.Remove(p.SteamID);
                        p.PrintToChat("[ZR Tools] Recording stopped; completed jumps kept.");
                    }
                    else if (action == "status")
                        p.PrintToChat(
                            $"[ZR Tools] Jump capture {session.Completed}/10; {(session.Trial == null ? "waiting for jump" : "in flight / landing")}."
                        );
                    else
                        p.PrintToChat("[ZR Tools] Use start, status or stop.");
                }
                else
                    p.PrintToChat("[ZR Tools] No active jump recording. Use !zrjumpcapture start.");
            });
        RegisterEventHandler<EventPlayerJump>(
            (e, i) =>
            {
                if (
                    e.Userid is not { } p
                    || p.IsBot
                    || !jumpDemonstrations.TryGetValue(p.SteamID, out var session)
                    || ReadJumpSample(p) is not { } sample
                )
                    return HookResult.Continue;
                if (session.Trial is { } prior)
                {
                    if (sample.Time - prior.Takeoff.Time < .1f)
                        return HookResult.Continue;
                    FinishJumpTrial(session, "next_jump");
                    if (session.Completed >= 10)
                        return HookResult.Continue;
                }
                var trial = new JumpTrial
                {
                    Number = ++session.Attempts,
                    Takeoff = sample,
                    Window = new(sample.Time),
                };
                trial.Samples.AddRange(session.Before);
                trial.Samples.Add(sample);
                session.Trial = trial;
                return HookResult.Continue;
            }
        );
        AddTimer(
            .05f,
            () =>
            {
                foreach (var session in jumpDemonstrations.Values.ToArray())
                {
                    if (
                        !session.Player.IsValid
                        || session.Map != Server.MapName
                        || (DateTime.UtcNow - session.Started).TotalMinutes > 15
                    )
                    {
                        FinishJumpTrial(session, "session_ended", false);
                        WriteJumpIndex(session, "session_ended");
                        jumpDemonstrations.Remove(session.SteamId);
                        continue;
                    }
                    var sample = ReadJumpSample(session.Player);
                    if (sample == null)
                    {
                        bool died =
                            session.Player.PlayerPawn.Value is { IsValid: true } dead && dead.LifeState != 0;
                        FinishJumpTrial(session, died ? "died" : "non_walking", died);
                        session.Before.Clear();
                        continue;
                    }
                    // Fall back to physical takeoff when player_jump is not emitted by this server.
                    var previous = session.Before.LastOrDefault();
                    if (
                        session.Trial == null
                        && previous is { Grounded: true }
                        && !sample.Grounded
                        && sample.Vz > 80
                    )
                    {
                        var detected = new JumpTrial
                        {
                            Number = ++session.Attempts,
                            Takeoff = sample,
                            Window = new(sample.Time),
                        };
                        detected.Samples.AddRange(session.Before);
                        session.Trial = detected;
                        Console.WriteLine(
                            $"[ZRJumpCapture] Physical takeoff player={session.Name}; attempt={session.Attempts}; vz={sample.Vz:F1}"
                        );
                    }
                    session.Before.Enqueue(sample);
                    while (session.Before.Count > 0 && sample.Time - session.Before.Peek().Time > 1.2f)
                        session.Before.Dequeue();
                    if (session.Trial is not { } trial)
                        continue;
                    trial.Samples.Add(sample);
                    string? end = trial.Window.Sample(sample.Time, sample.Grounded);
                    if (end != null)
                        FinishJumpTrial(session, end);
                }
            },
            CounterStrikeSharp.API.Modules.Timers.TimerFlags.REPEAT
        );
        RegisterListener<Listeners.OnMapEnd>(() => StopJumpDemonstrations("map_ended"));
    }
}
