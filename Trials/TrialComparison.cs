using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Modules.Commands;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private const string CandidateKey = "Nvm.ZRTools.TrialRoute";

    private sealed record Comparison(
        string Map,
        TrialSettings Settings,
        float Earliest,
        Task<WaypointPlan?> Review
    );

    private Comparison? pendingComparison;

    // Unattended console only. Compare schedules one retry. Candidate replays
    // an existing proposal after an operator reloads a map to reset difficulty.
    private void StartComparison(CommandInfo command, bool candidate)
    {
        bool optional = command.ArgCount == 5 && command.GetArg(4) == "optional_pickups";
        if (
            trial != null
            || pendingComparison != null
            || ctArmed
            || Utilities.GetPlayers().Any(p => !p.IsBot)
        )
        {
            command.ReplyToCommand("[ZRCT] Comparison needs an idle, empty server.");
            return;
        }
        try
        {
            if (
                (command.ArgCount != 4 && !optional)
                || !int.TryParse(command.GetArg(2), out int seconds)
                || seconds is < 30 or > 1800
                || !int.TryParse(command.GetArg(3), out int hold)
                || hold < (candidate ? 0 : 1)
                || hold > CtSteps().Count
            )
            {
                command.ReplyToCommand(
                    "[ZRCT] Usage: css_zr_ct_test compare|candidate seconds hold_before [optional_pickups]"
                );
                return;
            }
            if (candidate)
            {
                string file = Path.Combine(
                    Path.GetDirectoryName(CtFile())!,
                    "..",
                    "reviews",
                    Server.MapName + ".proposals.json"
                );
                var plan = JsonSerializer.Deserialize<WaypointPlan>(File.ReadAllText(file), RouteJson);
                if (plan == null)
                    throw new InvalidDataException("Missing waypoint proposal.");
                StartCandidate(plan, seconds, hold, optional);
            }
            else
            {
                var version = File.GetLastWriteTimeUtc(CtFile());
                StartTrial(null);
                if (trial == null)
                    return;
                trial.CompareCtVersion = version;
                trial.LimitSeconds = seconds;
                trial.HoldBefore = hold;
                trial.ContinueRecordedPickups = optional;
            }
            command.ReplyToCommand(
                $"[ZRCT] menu setup active={trial != null} candidate={candidate} hold={hold}"
            );
        }
        catch (Exception ex)
        {
            command.ReplyToCommand("[ZRCT] Skipped comparison: " + ex.Message);
        }
    }

    private void StartCandidate(WaypointPlan plan, int seconds, int hold, bool optional)
    {
        string json = JsonSerializer.Serialize(plan.Apply(ReadEditor()), RouteJson);
        StartTrial(null);
        if (trial == null)
            return;
        trial.LimitSeconds = seconds;
        trial.HoldBefore = hold == 0 ? null : hold;
        trial.ContinueRecordedPickups = optional;
        SetCandidate(plan, json, hold);
    }

    private static void SetCandidate(WaypointPlan plan, string json, int hold)
    {
        AppDomain.CurrentDomain.SetData(CandidateKey, json);
        Console.WriteLine(
            $"[ZRCT] Candidate active at #{plan.Moves[0].Point} for this trial only. Hold={hold}."
        );
    }

    // Only natural completion can start a second pass. Stop, abort, unload
    // and map changes all go directly to StopCt and cancel the pending pass.
    private void CompleteTrial()
    {
        if (trial is not { CompareCtVersion: not null } run)
        {
            StopCt();
            return;
        }
        // Keep the existing quota through review. Emptying a running
        // server and refilling it mid-round can leave CS2 with no bots.
        EndPlayback(keepRoster: true);
        if (reviewDone == null)
        {
            RestoreTrial();
            return;
        }
        pendingComparison = new(Server.MapName, run, Server.CurrentTime + 10, reviewDone);
    }

    private void AdvanceComparison()
    {
        if (pendingComparison is not { } pending || Server.CurrentTime < pending.Earliest)
            return;
        pendingComparison = null;
        try
        {
            var settings = pending.Settings;
            if (
                !ReferenceEquals(trial, settings)
                || Server.MapName != pending.Map
                || ctArmed
                || Utilities.GetPlayers().Any(p => !p.IsBot)
                || !pending.Review.IsCompletedSuccessfully
                || pending.Review.Result is not { Moves.Count: 1 } plan
                || File.GetLastWriteTimeUtc(CtFile()) != settings.CompareCtVersion
                || settings.HoldBefore is not int hold
                || hold > CtSteps().Count
            )
            {
                Console.WriteLine("[ZRCT] No applicable comparison for this session.");
                StopCt();
                return;
            }
            var json = JsonSerializer.Serialize(plan.Apply(ReadEditor()), RouteJson);
            SetCandidate(plan, json, hold);
            // Reuse the normal stable-roster checks before restarting.
            // Clear the comparison flag so this is the only replay.
            settings.CompareCtVersion = null;
            settings.Armed = false;
            settings.Started = Server.CurrentTime;
            settings.Next = Server.CurrentTime + 1;
            settings.Roster = null;
            ctIndex = 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("[ZRCT] Comparison cancelled: " + ex.Message);
            StopCt();
        }
    }
}
